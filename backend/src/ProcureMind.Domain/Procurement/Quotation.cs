using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class Quotation : EntityBase
{
    public Guid RfqId { get; set; }

    public Guid VendorId { get; set; }

    public string? QuotationNumber { get; set; }

    public DateOnly QuotationDate { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    public string CurrencyCode { get; set; } = "INR";

    public decimal Subtotal { get; set; }

    public decimal TaxTotal { get; set; }

    public decimal DiscountTotal { get; set; }

    public decimal GrandTotal { get; set; }

    public int? DeliveryDays { get; set; }

    public int? WarrantyMonths { get; set; }

    public string? PaymentTerms { get; set; }

    public QuotationStatus Status { get; set; } = QuotationStatus.Received;

    public List<QuotationItem> Items { get; set; } = [];
}