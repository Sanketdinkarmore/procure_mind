using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class Rfq : EntityBase
{
    public string RfqNumber { get; set; } = string.Empty;

    public Guid PurchaseRequestId { get; set; }

    public DateOnly IssueDate { get; set; }

    public DateOnly ClosingDate { get; set; }

    public string CurrencyCode { get; set; } = "INR";

    public string? Description { get; set; }

    public RfqStatus Status { get; set; } = RfqStatus.Draft;

    public Guid CreatedByUserId { get; set; }

    public DateTime? IssuedAtUtc { get; set; }

    public List<RfqItem> Items { get; set; } = [];

    public List<RfqVendor> Vendors { get; set; } = [];

    public List<RfqCommunication> Communications { get; set; } = [];

    public List<RfqDocument> Documents { get; set; } = [];
}
