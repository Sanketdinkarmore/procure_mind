using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>An invoiced line, optionally tied to the ordered line it bills.</summary>
public class InvoiceItem : EntityBase
{
    public Guid InvoiceId { get; set; }

    public Guid? PurchaseOrderItemId { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal TaxRate { get; set; }

    public decimal LineTotal { get; set; }
}
