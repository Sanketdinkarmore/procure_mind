namespace ProcureMind.Application.Procurement;

/// <summary>
/// Queues a persisted Pending extraction for background processing.
/// </summary>
public interface IQuotationExtractionQueue
{
    ValueTask EnqueueAsync(Guid extractionId, CancellationToken cancellationToken = default);
}
