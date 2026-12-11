namespace ProcureMind.Application.Procurement;

public static class PurchaseRequestCalculator
{
    public static decimal CalculateLineTotal(decimal quantity, decimal unitPrice)
        => Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

    public static decimal CalculateTotal(IEnumerable<PurchaseRequestItemInput> items)
        => Math.Round(
            items.Sum(item => CalculateLineTotal(item.Quantity, item.EstimatedUnitPrice)),
            2,
            MidpointRounding.AwayFromZero);
}
