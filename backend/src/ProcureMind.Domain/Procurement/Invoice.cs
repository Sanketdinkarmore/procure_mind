using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A vendor invoice uploaded by finance. The uploaded file and the AI extraction are
/// kept on the invoice; the financial result always comes from three-way matching.
/// </summary>
public class Invoice : EntityBase
{
    /// <summary>Null until the invoice number is known (from upload or extraction).</summary>
    public string? InvoiceNumber { get; set; }

    /// <summary>Upper-cased, punctuation-free form used for duplicate detection.</summary>
    public string? NormalizedInvoiceNumber { get; set; }

    public Guid VendorId { get; set; }

    public Guid? PurchaseOrderId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/pdf";

    public long FileSize { get; set; }

    public string? Sha256Hash { get; set; }

    public DateOnly? InvoiceDate { get; set; }

    public DateOnly? DueDate { get; set; }

    public string CurrencyCode { get; set; } = "INR";

    public decimal Subtotal { get; set; }

    public decimal TaxTotal { get; set; }

    public decimal DiscountTotal { get; set; }

    public decimal GrandTotal { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Uploaded;

    public bool IsDuplicate { get; set; }

    public string? Notes { get; set; }

    public string? ExtractedJson { get; set; }

    public string? ExtractionProvider { get; set; }

    public string? ExtractionModel { get; set; }

    public string? ExtractionError { get; set; }

    public int? ExtractionDurationMs { get; set; }

    public Guid UploadedByUserId { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }

    public List<InvoiceItem> Items { get; set; } = [];

    public List<InvoiceMatchingResult> MatchingResults { get; set; } = [];

    public List<InvoiceApproval> Approvals { get; set; } = [];

    public List<InvoicePayment> Payments { get; set; } = [];
}
