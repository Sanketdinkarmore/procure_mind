using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class QuotationItem : EntityBase
{
    public Guid QuotationId { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal TaxRate { get; set; }

    public decimal Discount { get; set; }

    public decimal LineTotal { get; set; }

    public Guid? MatchedPurchaseRequestItemId { get; set; }
}