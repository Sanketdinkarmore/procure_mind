using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class RfqVendor : EntityBase
{
    public Guid RfqId { get; set; }

    public Guid VendorId { get; set; }

    /// <summary>Null until a communication has been attempted for this invitation.</summary>
    public RfqCommunicationStatus? CommunicationStatus { get; set; }

    public DateTime? SentAtUtc { get; set; }

    public DateTime? ResponseReceivedAtUtc { get; set; }
}
