using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// One delivery attempt (or simulation) for an RFQ invitation. Rows are append-only
/// history: a retry adds a row rather than rewriting the previous attempt.
/// </summary>
public class RfqCommunication : EntityBase
{
    public Guid RfqId { get; set; }

    public Guid? RfqVendorId { get; set; }

    public RfqCommunicationMode Mode { get; set; } = RfqCommunicationMode.Demo;

    public RfqCommunicationStatus Status { get; set; } = RfqCommunicationStatus.Queued;

    public string Recipient { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public string? ProviderMessageId { get; set; }

    public int AttemptCount { get; set; } = 1;

    public string? LastError { get; set; }

    public DateTime? SentAtUtc { get; set; }
}
