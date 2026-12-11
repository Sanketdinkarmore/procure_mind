using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class PurchaseRequestCalculatorTests
{
    private static PurchaseRequestItemInput Item(decimal quantity, decimal unitPrice) =>
        new("Item", null, quantity, "Unit", unitPrice, null);

    [Fact]
    public void Line_total_rounds_to_two_decimals()
    {
        Assert.Equal(33.33m, PurchaseRequestCalculator.CalculateLineTotal(3m, 11.11m));
    }

    [Fact]
    public void Line_total_handles_fractional_quantities()
    {
        Assert.Equal(45.00m, PurchaseRequestCalculator.CalculateLineTotal(2.5m, 18m));
    }

    [Fact]
    public void Total_sums_all_line_totals()
    {
        var total = PurchaseRequestCalculator.CalculateTotal(
        [
            Item(10m, 18_000m),
            Item(2m, 500m),
            Item(1.5m, 0.33m)
        ]);

        Assert.Equal(180_000m + 1_000m + 0.50m, total);
    }

    [Fact]
    public void Total_of_no_items_is_zero()
    {
        Assert.Equal(0m, PurchaseRequestCalculator.CalculateTotal([]));
    }
}
