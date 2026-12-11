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

/// <summary>
/// In-process queue for quotation extractions. Every run is persisted as a Pending
/// extraction row first, so a crashed or restarted API can recover outstanding work
/// on the next start instead of losing it.
/// </summary>
public sealed class QuotationExtractionQueue : IQuotationExtractionQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(Guid extractionId, CancellationToken cancellationToken = default) =>
        _channel.Writer.WriteAsync(extractionId, cancellationToken);

    internal IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}

public sealed class QuotationExtractionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly QuotationExtractionQueue _queue;
    private readonly ILogger<QuotationExtractionWorker> _logger;

    public QuotationExtractionWorker(
        IServiceScopeFactory scopeFactory,
        QuotationExtractionQueue queue,
        ILogger<QuotationExtractionWorker> logger)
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
            await foreach (var extractionId in _queue.ReadAllAsync(stoppingToken))
            {
                await ProcessAsync(extractionId, stoppingToken);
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

            var pending = await dbContext.QuotationExtractions
                .AsNoTracking()
                .Where(extraction => extraction.Status == QuotationExtractionStatus.Pending)
                .OrderBy(extraction => extraction.CreatedAtUtc)
                .Select(extraction => extraction.Id)
                .ToListAsync(cancellationToken);

            foreach (var extractionId in pending)
            {
                await _queue.EnqueueAsync(extractionId, cancellationToken);
            }

            if (pending.Count > 0)
            {
                _logger.LogInformation(
                    "Recovered {Count} pending quotation extraction(s) after startup.",
                    pending.Count);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Could not recover pending quotation extractions.");
        }
    }

    private async Task ProcessAsync(Guid extractionId, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<QuotationExtractionProcessor>();
            await processor.ProcessAsync(extractionId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host is shutting down.
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Unhandled quotation extraction worker error for {ExtractionId}.",
                extractionId);
        }
    }
}
