using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using ProcureMind.Application.Notifications;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Notifications;

/// <summary>
/// Runs the two scheduled procurement jobs the workflow depends on: escalating approval
/// steps that breach their service level, and sending one daily digest per opted-in user.
/// Both are best-effort; a failure is logged and retried on the next pass.
/// </summary>
public sealed class OperationsMonitorService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OperationsMonitorService> _logger;
    private DateOnly? _lastDigestDate;

    public OperationsMonitorService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<OperationsMonitorService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.Equals(_configuration["Monitor:Enabled"], "false", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Procurement monitor is disabled by configuration.");
            return;
        }

        var intervalMinutes = int.TryParse(_configuration["Monitor:IntervalMinutes"], out var minutes)
            ? Math.Clamp(minutes, 1, 1440)
            : 15;

        var slaHours = int.TryParse(_configuration["Approvals:SlaHours"], out var hours)
            ? Math.Clamp(hours, 1, 720)
            : 24;

        var digestHour = int.TryParse(_configuration["Digest:HourUtc"], out var hour)
            ? Math.Clamp(hour, 0, 23)
            : 7;

        // Let the application finish starting before the first pass.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken).ConfigureAwait(false);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        do
        {
            try
            {
                await EscalateAsync(slaHours, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "Approval escalation pass failed.");
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            if (DateTime.UtcNow.Hour >= digestHour && _lastDigestDate != today)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
                    var sent = await notifications.SendDailyDigestsAsync(stoppingToken);
                    _lastDigestDate = today;
                    _logger.LogInformation("Daily procurement digest queued for {Count} user(s).", sent);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogWarning(exception, "Daily digest pass failed.");
                }
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task EscalateAsync(int slaHours, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ProcureMindDbContext>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var threshold = DateTime.UtcNow.AddHours(-slaHours);

        var steps = await dbContext.ApprovalInstanceSteps
            .Where(step => step.EscalatedAtUtc == null && step.CreatedAtUtc < threshold)
            .Join(
                dbContext.ApprovalInstances.Where(instance =>
                    instance.Status == ApprovalInstanceStatus.Pending),
                step => step.ApprovalInstanceId,
                instance => instance.Id,
                (step, instance) => new { Step = step, Instance = instance })
            .Where(row => row.Instance.CurrentStep == row.Step.StepNumber)
            .ToListAsync(cancellationToken);

        foreach (var row in steps)
        {
            var request = await dbContext.PurchaseRequests
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    entity => entity.Id == row.Instance.PurchaseRequestId, cancellationToken);

            if (request is null)
            {
                continue;
            }

            var instance = await dbContext.ApprovalInstances
                .AsNoTracking()
                .Include(entity => entity.Steps)
                .SingleAsync(entity => entity.Id == row.Instance.Id, cancellationToken);

            var waited = (int)Math.Max(
                (DateTime.UtcNow - row.Step.CreatedAtUtc).TotalHours,
                slaHours);

            row.Step.EscalatedAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            await notifications.NotifyApprovalEscalatedAsync(
                request, instance, row.Step.StepNumber, waited, cancellationToken);

            _logger.LogInformation(
                "Escalated purchase request {RequestNumber} step {Step} after {Hours}h.",
                request.RequestNumber,
                row.Step.StepNumber,
                waited);
        }
    }
}
