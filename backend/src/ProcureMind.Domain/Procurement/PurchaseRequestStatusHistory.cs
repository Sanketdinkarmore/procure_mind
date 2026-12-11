using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class PurchaseRequestStatusHistory : EntityBase
{
    public Guid PurchaseRequestId { get; set; }

    public PurchaseRequestStatus? FromStatus { get; set; }

    public PurchaseRequestStatus ToStatus { get; set; }

    public Guid ChangedByUserId { get; set; }

    public string? Comment { get; set; }
}
