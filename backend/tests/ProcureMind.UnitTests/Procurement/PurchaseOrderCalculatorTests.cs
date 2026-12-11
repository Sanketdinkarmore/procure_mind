using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class PurchaseOrderCalculatorTests
{
    private static PurchaseOrderItem Line(decimal quantity, decimal unitPrice) =>
        new()
        {
            Description = "Monitor",
            Quantity = quantity,
            UnitPrice = unitPrice,
            LineTotal = quantity * unitPrice
        };

    [Fact]
    public void Sums_the_copied_line_totals()
    {
        var items = new[] { Line(2, 100m), Line(3, 50m) };

        Assert.Equal(350m, PurchaseOrderCalculator.SumLineTotals(items));
    }

    [Fact]
    public void Line_totals_match_the_quotation_grand_total()
    {
        var items = new[] { Line(2, 100m), Line(3, 50m) };

        Assert.True(PurchaseOrderCalculator.LineTotalsMatchQuotation(items, 350m));
        Assert.True(PurchaseOrderCalculator.LineTotalsMatchQuotation(items, 350.01m));
        Assert.False(PurchaseOrderCalculator.LineTotalsMatchQuotation(items, 351m));
    }

    [Fact]
    public void Accepted_quantity_aggregates_every_receipt_for_a_line()
    {
        var itemId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var receiptLines = new[]
        {
            new GoodsReceiptLine { PurchaseOrderItemId = itemId, AcceptedQuantity = 4m },
            new GoodsReceiptLine { PurchaseOrderItemId = itemId, AcceptedQuantity = 3m },
            new GoodsReceiptLine { PurchaseOrderItemId = otherId, AcceptedQuantity = 99m }
        };

        Assert.Equal(7m, PurchaseOrderCalculator.AcceptedFor(receiptLines, itemId));
    }
}
