using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A purchase order generated from an approved vendor selection. Once issued it is
/// immutable: every permitted amendment records a <see cref="PurchaseOrderRevision"/>
/// instead of silently rewriting history.
/// </summary>
public class PurchaseOrder : EntityBase
{
    public string PoNumber { get; set; } = string.Empty;

    public Guid PurchaseRequestId { get; set; }

    public Guid RfqId { get; set; }

    public Guid VendorId { get; set; }

    public Guid VendorSelectionId { get; set; }

    public Guid QuotationId { get; set; }

    public DateOnly IssueDate { get; set; }

    public DateOnly? ExpectedDeliveryDate { get; set; }

    public string CurrencyCode { get; set; } = "INR";

    public string? PaymentTerms { get; set; }

    public decimal Subtotal { get; set; }

    public decimal TaxTotal { get; set; }

    public decimal DiscountTotal { get; set; }

    public decimal GrandTotal { get; set; }

    public string? TermsAndConditions { get; set; }

    public string? Notes { get; set; }

    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;

    public Guid CreatedByUserId { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }

    public DateTime? IssuedAtUtc { get; set; }

    /// <summary>1 for the original order; each amendment increments it.</summary>
    public int RevisionNumber { get; set; } = 1;

    public List<PurchaseOrderItem> Items { get; set; } = [];

    public List<PurchaseOrderRevision> Revisions { get; set; } = [];

    public List<PurchaseOrderCommunication> Communications { get; set; } = [];

    public List<GoodsReceipt> Receipts { get; set; } = [];
}
