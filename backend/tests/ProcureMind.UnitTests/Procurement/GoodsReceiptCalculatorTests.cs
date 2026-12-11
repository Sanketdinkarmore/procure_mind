using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class GoodsReceiptCalculatorTests
{
    [Fact]
    public void Remaining_is_ordered_minus_previously_accepted()
    {
        Assert.Equal(7m, GoodsReceiptCalculator.Remaining(10m, 3m));
    }

    [Fact]
    public void Accepted_excludes_damaged_and_rejected_units()
    {
        Assert.Equal(6m, GoodsReceiptCalculator.Accepted(10m, 2m, 2m));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(-1, 0, 0)]
    public void Received_quantity_must_be_positive(decimal received, decimal damaged, decimal rejected)
    {
        var error = GoodsReceiptCalculator.Validate(
            new GoodsReceiptLineInput(10, 0, received, damaged, rejected));

        Assert.NotNull(error);
        Assert.Contains("greater than zero", error);
    }

    [Fact]
    public void Damaged_and_rejected_cannot_be_negative()
    {
        var error = GoodsReceiptCalculator.Validate(
            new GoodsReceiptLineInput(10, 0, 5, -1, 0));

        Assert.NotNull(error);
        Assert.Contains("cannot be negative", error);
    }

    [Fact]
    public void Damaged_and_rejected_cannot_exceed_received()
    {
        var error = GoodsReceiptCalculator.Validate(
            new GoodsReceiptLineInput(10, 0, 5, 3, 3));

        Assert.NotNull(error);
        Assert.Contains("cannot exceed the received quantity", error);
    }

    [Fact]
    public void Cannot_receive_more_than_the_remaining_quantity()
    {
        var error = GoodsReceiptCalculator.Validate(
            new GoodsReceiptLineInput(10, 4, 7, 0, 0));

        Assert.NotNull(error);
        Assert.Contains("exceeds the remaining", error);
    }

    [Fact]
    public void Accepts_a_partial_delivery_within_the_remaining_quantity()
    {
        var error = GoodsReceiptCalculator.Validate(
            new GoodsReceiptLineInput(10, 4, 6, 1, 1));

        Assert.Null(error);
    }

    [Fact]
    public void Cannot_receive_a_line_that_is_already_full()
    {
        var error = GoodsReceiptCalculator.Validate(
            new GoodsReceiptLineInput(10, 10, 1, 0, 0));

        Assert.NotNull(error);
        Assert.Contains("already been fully received", error);
    }

    [Fact]
    public void Status_becomes_fully_received_only_when_every_unit_is_accepted()
    {
        Assert.Equal(
            PurchaseOrderStatus.PartiallyReceived,
            GoodsReceiptCalculator.StatusAfterReceipt(10, 9));

        Assert.Equal(
            PurchaseOrderStatus.FullyReceived,
            GoodsReceiptCalculator.StatusAfterReceipt(10, 10));

        Assert.Equal(
            PurchaseOrderStatus.PartiallyReceived,
            GoodsReceiptCalculator.StatusAfterReceipt(10, 0));
    }
}
