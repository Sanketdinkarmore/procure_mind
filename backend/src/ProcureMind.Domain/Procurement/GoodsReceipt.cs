using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A physical delivery against a purchase order. Multiple receipts per order are
/// supported, so partial deliveries accumulate instead of overwriting one another.
/// </summary>
public class GoodsReceipt : EntityBase
{
    public string ReceiptNumber { get; set; } = string.Empty;

    public Guid PurchaseOrderId { get; set; }

    public DateOnly ReceivedDate { get; set; }

    public Guid ReceivedByUserId { get; set; }

    public string? DeliveryReference { get; set; }

    public string? Notes { get; set; }

    public List<GoodsReceiptLine> Lines { get; set; } = [];
}
