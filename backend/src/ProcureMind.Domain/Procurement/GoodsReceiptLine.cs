using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// Per-line delivery quantities. Damaged and rejected units are recorded separately
/// and are excluded from the accepted quantity.
/// </summary>
public class GoodsReceiptLine : EntityBase
{
    public Guid GoodsReceiptId { get; set; }

    public Guid PurchaseOrderItemId { get; set; }

    public decimal OrderedQuantity { get; set; }

    public decimal PreviouslyReceivedQuantity { get; set; }

    public decimal ReceivedQuantity { get; set; }

    public decimal DamagedQuantity { get; set; }

    public decimal RejectedQuantity { get; set; }

    public decimal AcceptedQuantity { get; set; }
}
