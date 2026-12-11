namespace ProcureMind.Domain.Procurement;

public enum PurchaseRequestStatus
{
    Draft,
    Submitted,
    PendingApproval,
    ChangesRequested,
    Approved,
    Rejected,
    Cancelled,
    InSourcing,
    Completed
}
