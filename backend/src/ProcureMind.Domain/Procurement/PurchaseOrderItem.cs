using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A committed order line. Amounts are copied from the selected quotation; goods
/// receipt quantities are tracked per line and never modify the ordered quantity
/// except through a recorded amendment.
/// </summary>
public class PurchaseOrderItem : EntityBase
{
    public Guid PurchaseOrderId { get; set; }

    public string Description { get; set; } = string.Empty;

    public string UnitOfMeasure { get; set; } = "Unit";

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal TaxRate { get; set; }

    public decimal Discount { get; set; }

    public decimal LineTotal { get; set; }

    public Guid? SourceQuotationItemId { get; set; }
}
