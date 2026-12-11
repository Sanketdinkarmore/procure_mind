using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class QuotationCalculatorTests
{
    private static QuotationItemRequest Item(
        decimal quantity,
        decimal unitPrice,
        decimal taxRate = 0m,
        decimal discount = 0m) =>
        new("Item", quantity, unitPrice, taxRate, discount);

    [Fact]
    public void Line_total_combines_price_tax_and_discount()
    {
        // 10 * 100 = 1000; tax 18% = 180; discount 50 => 1130
        Assert.Equal(1130m, QuotationCalculator.CalculateLineTotal(10m, 100m, 18m, 50m));
    }

    [Fact]
    public void Line_total_with_no_tax_or_discount()
    {
        Assert.Equal(250m, QuotationCalculator.CalculateLineTotal(5m, 50m, 0m, 0m));
    }

    [Fact]
    public void Totals_sum_all_items()
    {
        var items = new[]
        {
            Item(10m, 100m, 18m, 50m),
            Item(2m, 500m, 5m, 0m)
        };

        var (subtotal, taxTotal, discountTotal, grandTotal) =
            QuotationCalculator.CalculateTotals(items);

        Assert.Equal(1000m + 1000m, subtotal);
        Assert.Equal(180m + 50m, taxTotal);
        Assert.Equal(50m, discountTotal);
        Assert.Equal(subtotal + taxTotal - discountTotal, grandTotal);
    }

    [Fact]
    public void Totals_of_no_items_are_zero()
    {
        var (subtotal, taxTotal, discountTotal, grandTotal) =
            QuotationCalculator.CalculateTotals(Array.Empty<QuotationItemRequest>());

        Assert.Equal(0m, subtotal);
        Assert.Equal(0m, taxTotal);
        Assert.Equal(0m, discountTotal);
        Assert.Equal(0m, grandTotal);
    }

    [Fact]
    public void Calculate_grand_total_subtracts_discount()
    {
        Assert.Equal(1130m, QuotationCalculator.CalculateGrandTotal(1000m, 180m, 50m));
    }
}
