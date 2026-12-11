namespace ProcureMind.Domain.Procurement;

public enum InvoiceStatus
{
    Uploaded,
    Processing,
    NeedsReview,
    Matched,
    Discrepancy,
    PendingFinanceApproval,
    ApprovedForPayment,
    Rejected,
    PartiallyPaid,
    Paid,
    Cancelled
}

public enum InvoiceMatchingStatus
{
    Matched,
    Discrepancy
}

public enum InvoiceDiscrepancyType
{
    Vendor,
    Reference,
    Currency,
    Quantity,
    Price,
    Tax,
    Total
}

public enum InvoiceDiscrepancySeverity
{
    Low,
    Medium,
    High
}

public enum InvoiceApprovalDecision
{
    Approved,
    Rejected
}

public enum InvoicePaymentStatus
{
    Recorded
}
