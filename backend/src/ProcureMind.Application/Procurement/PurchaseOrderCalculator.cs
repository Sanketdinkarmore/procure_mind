using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

/// <summary>
/// Deterministic purchase-order figures. A PO never recomputes money from AI input:
/// subtotal, tax, discount and grand total are copied from the selected quotation and
/// only checked against the copied line items.
/// </summary>
public static class PurchaseOrderCalculator
{
    private const decimal Tolerance = 0.01m;

    public static decimal SumLineTotals(IEnumerable<PurchaseOrderItem> items) =>
        items.Sum(item => item.LineTotal);

    /// <summary>True when the copied line totals agree with the quotation grand total.</summary>
    public static bool LineTotalsMatchQuotation(
        IEnumerable<PurchaseOrderItem> items,
        decimal quotationGrandTotal) =>
        Math.Abs(SumLineTotals(items) - quotationGrandTotal) <= Tolerance;

    /// <summary>Accepted quantity across all receipts for one ordered line.</summary>
    public static decimal AcceptedFor(
        IEnumerable<GoodsReceiptLine> receiptLines,
        Guid purchaseOrderItemId) =>
        receiptLines
            .Where(line => line.PurchaseOrderItemId == purchaseOrderItemId)
            .Sum(line => line.AcceptedQuantity);
}
