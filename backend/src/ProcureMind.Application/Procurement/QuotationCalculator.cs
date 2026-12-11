namespace ProcureMind.Application.Procurement;

/// <summary>
/// Pure calculation helpers for quotation line items and totals. Kept free of
/// persistence so they can be unit tested and reused by the service.
/// </summary>
public static class QuotationCalculator
{
    public static decimal CalculateLineTotal(
        decimal quantity,
        decimal unitPrice,
        decimal taxRate,
        decimal discount)
    {
        var lineTotal = quantity * unitPrice;
        var taxAmount = lineTotal * (taxRate / 100m);
        var discounted = lineTotal - discount;
        return discounted + taxAmount;
    }

    public static decimal CalculateSubtotal(IEnumerable<QuotationItemRequest> items) =>
        items.Sum(item => item.Quantity * item.UnitPrice);

    public static decimal CalculateTaxTotal(IEnumerable<QuotationItemRequest> items) =>
        items.Sum(item => (item.Quantity * item.UnitPrice) * (item.TaxRate / 100m));

    public static decimal CalculateDiscountTotal(IEnumerable<QuotationItemRequest> items) =>
        items.Sum(item => item.Discount);

    public static decimal CalculateGrandTotal(
        decimal subtotal,
        decimal taxTotal,
        decimal discountTotal) =>
        subtotal + taxTotal - discountTotal;

    public static (decimal Subtotal, decimal TaxTotal, decimal DiscountTotal, decimal GrandTotal)
        CalculateTotals(IEnumerable<QuotationItemRequest> items)
    {
        var subtotal = CalculateSubtotal(items);
        var taxTotal = CalculateTaxTotal(items);
        var discountTotal = CalculateDiscountTotal(items);
        var grandTotal = CalculateGrandTotal(subtotal, taxTotal, discountTotal);
        return (subtotal, taxTotal, discountTotal, grandTotal);
    }
}
