using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;
using ProcureMind.Infrastructure.Procurement;

namespace ProcureMind.Infrastructure.Ai;

public sealed class QuotationComparisonQueue : IQuotationComparisonQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(Guid recommendationId, CancellationToken cancellationToken = default) =>
        _channel.Writer.WriteAsync(recommendationId, cancellationToken);

    internal IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>
/// Processes AI comparison runs in the background. Pending rows are persisted first,
/// so a restart recovers outstanding work instead of losing the request.
/// </summary>
public sealed class QuotationComparisonWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly QuotationComparisonQueue _queue;
    private readonly ILogger<QuotationComparisonWorker> _logger;

    public QuotationComparisonWorker(
        IServiceScopeFactory scopeFactory,
        QuotationComparisonQueue queue,
        ILogger<QuotationComparisonWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _queue = queue;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RecoverPendingAsync(stoppingToken);

        try
        {
            await foreach (var recommendationId in _queue.ReadAllAsync(stoppingToken))
            {
                await ProcessAsync(recommendationId, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Host is shutting down.
        }
    }

    private async Task RecoverPendingAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ProcureMindDbContext>();

            var pending = await dbContext.AiRecommendations
                .AsNoTracking()
                .Where(item => item.Status == AiRecommendationStatus.Pending)
                .OrderBy(item => item.CreatedAtUtc)
                .Select(item => item.Id)
                .ToListAsync(cancellationToken);

            foreach (var recommendationId in pending)
            {
                await _queue.EnqueueAsync(recommendationId, cancellationToken);
            }

            if (pending.Count > 0)
            {
                _logger.LogInformation(
                    "Recovered {Count} pending AI comparison run(s) after startup.",
                    pending.Count);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Could not recover pending AI comparison runs.");
        }
    }

    private async Task ProcessAsync(Guid recommendationId, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<QuotationComparisonProcessor>();
            await processor.ProcessAsync(recommendationId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host is shutting down.
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Unhandled AI comparison worker error for {RecommendationId}.",
                recommendationId);
        }
    }
}
