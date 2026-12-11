using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>A finance decision on an invoice. The AI never writes one of these.</summary>
public class InvoiceApproval : EntityBase
{
    public Guid InvoiceId { get; set; }

    public Guid ApproverUserId { get; set; }

    public InvoiceApprovalDecision Decision { get; set; }

    public string? Comments { get; set; }

    public DateTime DecidedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Payment tracking only — no bank transfer is performed.</summary>
public class InvoicePayment : EntityBase
{
    public Guid InvoiceId { get; set; }

    public string PaymentReference { get; set; } = string.Empty;

    public DateOnly PaymentDate { get; set; }

    public decimal Amount { get; set; }

    public string CurrencyCode { get; set; } = "INR";

    public string PaymentMethod { get; set; } = "BankTransfer";

    public InvoicePaymentStatus Status { get; set; } = InvoicePaymentStatus.Recorded;

    public Guid RecordedByUserId { get; set; }
}
