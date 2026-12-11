using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

/// <summary>Inputs for validating one delivery line.</summary>
public readonly record struct GoodsReceiptLineInput(
    decimal OrderedQuantity,
    decimal PreviouslyAcceptedQuantity,
    decimal ReceivedQuantity,
    decimal DamagedQuantity,
    decimal RejectedQuantity);

/// <summary>
/// Deterministic goods-receipt rules. All quantity checks live here so the API,
/// the UI and the tests share one definition of what a valid delivery is.
/// </summary>
public static class GoodsReceiptCalculator
{
    public static decimal Remaining(decimal orderedQuantity, decimal previouslyAcceptedQuantity) =>
        orderedQuantity - previouslyAcceptedQuantity;

    /// <summary>Accepted = received minus damaged and rejected units.</summary>
    public static decimal Accepted(decimal received, decimal damaged, decimal rejected) =>
        received - damaged - rejected;

    /// <summary>Returns the validation error, or null when the line is acceptable.</summary>
    public static string? Validate(GoodsReceiptLineInput line)
    {
        if (line.ReceivedQuantity <= 0)
        {
            return "Received quantity must be greater than zero.";
        }

        if (line.DamagedQuantity < 0 || line.RejectedQuantity < 0)
        {
            return "Damaged and rejected quantities cannot be negative.";
        }

        if (line.DamagedQuantity + line.RejectedQuantity > line.ReceivedQuantity)
        {
            return "Damaged and rejected quantities cannot exceed the received quantity.";
        }

        var remaining = Remaining(line.OrderedQuantity, line.PreviouslyAcceptedQuantity);
        if (remaining <= 0)
        {
            return "This line has already been fully received.";
        }

        if (line.ReceivedQuantity > remaining)
        {
            return $"Received quantity {line.ReceivedQuantity:0.###} exceeds the remaining "
                + $"{remaining:0.###} on order.";
        }

        return null;
    }

    public static PurchaseOrderStatus StatusAfterReceipt(
        decimal orderedTotal,
        decimal acceptedTotal) =>
        acceptedTotal >= orderedTotal && orderedTotal > 0
            ? PurchaseOrderStatus.FullyReceived
            : PurchaseOrderStatus.PartiallyReceived;
}
