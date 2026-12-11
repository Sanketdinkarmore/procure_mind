namespace ProcureMind.Domain.Procurement;

public enum PurchaseOrderStatus
{
    Draft,
    PendingApproval,
    Approved,
    Issued,
    PartiallyReceived,
    FullyReceived,
    Closed,
    Cancelled
}
