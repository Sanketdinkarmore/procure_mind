using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// One delivery attempt (or demo simulation) of a purchase order to the vendor.
/// Rows are append-only so retries keep their history.
/// </summary>
public class PurchaseOrderCommunication : EntityBase
{
    public Guid PurchaseOrderId { get; set; }

    public RfqCommunicationMode Mode { get; set; } = RfqCommunicationMode.Demo;

    public RfqCommunicationStatus Status { get; set; } = RfqCommunicationStatus.Queued;

    public string Recipient { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public string? ProviderMessageId { get; set; }

    public int AttemptCount { get; set; } = 1;

    public string? LastError { get; set; }

    public DateTime? SentAtUtc { get; set; }
}
