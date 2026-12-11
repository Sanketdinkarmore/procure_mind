namespace ProcureMind.Domain.Procurement;

public enum ApprovalInstanceStatus
{
    Pending,
    Approved,
    Rejected,
    ChangesRequested,
    Cancelled
}

public enum ApprovalDecisionType
{
    Approved,
    Rejected,
    ChangesRequested
}
