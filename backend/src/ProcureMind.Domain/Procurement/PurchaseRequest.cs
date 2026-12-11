using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class PurchaseRequest : EntityBase
{
    public string RequestNumber { get; set; } = string.Empty;

    public Guid RequesterId { get; set; }

    public Guid DepartmentId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string BusinessJustification { get; set; } = string.Empty;

    public PurchaseRequestPriority Priority { get; set; } = PurchaseRequestPriority.Normal;

    public string CurrencyCode { get; set; } = "INR";

    public decimal EstimatedTotal { get; set; }

    public DateOnly RequestedDeliveryDate { get; set; }

    public PurchaseRequestStatus Status { get; set; } = PurchaseRequestStatus.Draft;

    public DateTime? SubmittedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public List<PurchaseRequestItem> Items { get; set; } = [];

    public List<PurchaseRequestStatusHistory> StatusHistory { get; set; } = [];

    public List<ApprovalInstance> Approvals { get; set; } = [];
}
