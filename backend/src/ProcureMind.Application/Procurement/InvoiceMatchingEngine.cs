namespace ProcureMind.Application.Procurement;

/// <summary>Tolerances applied by the deterministic three-way matcher.</summary>
public sealed record InvoiceMatchingTolerances(
    decimal Amount = 0.01m,
    decimal Price = 0.01m,
    decimal Quantity = 0m,
    decimal TaxRate = 0.01m);

/// <summary>One invoice line joined with the ordered line it bills.</summary>
public sealed record InvoiceMatchingLine(
    string Description,
    decimal OrderedQuantity,
    decimal AcceptedQuantity,
    decimal OrderedUnitPrice,
    decimal OrderedTaxRate,
    decimal OrderedDiscount,
    decimal InvoicedQuantity,
    decimal InvoicedUnitPrice,
    decimal InvoicedTaxRate,
    decimal InvoicedLineTotal);

public sealed record InvoiceMatchingExpectation(
    Guid VendorId,
    Guid InvoiceVendorId,
    Guid? PurchaseOrderId,
    Guid? InvoicePurchaseOrderId,
    string PurchaseOrderCurrency,
    string InvoiceCurrency,
    decimal InvoiceSubtotal,
    decimal InvoiceTaxTotal,
    decimal InvoiceDiscountTotal,
    decimal InvoiceGrandTotal,
    IReadOnlyList<InvoiceMatchingLine> Lines);

public sealed record InvoiceDiscrepancyDraft(
    string Type,
    string ExpectedValue,
    string ActualValue,
    string Severity,
    string Explanation);

public sealed record InvoiceMatchingOutcome(
    bool Matched,
    decimal ExpectedSubtotal,
    decimal ExpectedTaxTotal,
    decimal ExpectedGrandTotal,
    IReadOnlyList<InvoiceDiscrepancyDraft> Discrepancies);

/// <summary>
/// Deterministic three-way matching (purchase order + accepted goods + invoice).
/// The AI may explain the output but never produces the financial result; every
/// amount here is calculated from the ordered lines and the accepted quantities.
/// </summary>
public static class InvoiceMatchingEngine
{
    public static InvoiceMatchingOutcome Match(
        InvoiceMatchingExpectation expectation,
        InvoiceMatchingTolerances? tolerances = null)
    {
        var rules = tolerances ?? new InvoiceMatchingTolerances();
        var discrepancies = new List<InvoiceDiscrepancyDraft>();

        if (expectation.PurchaseOrderId is null || expectation.InvoicePurchaseOrderId is null)
        {
            discrepancies.Add(new InvoiceDiscrepancyDraft(
                "REFERENCE",
                "A purchase order is associated with the invoice",
                expectation.InvoicePurchaseOrderId is null
                    ? "No purchase order associated"
                    : "No purchase order on the matching run",
                "HIGH",
                "The invoice must be associated with the purchase order it bills before it can be approved."));
        }

        if (expectation.VendorId != expectation.InvoiceVendorId)
        {
            discrepancies.Add(new InvoiceDiscrepancyDraft(
                "VENDOR",
                "Invoice vendor matches the purchase order vendor",
                "Different vendor",
                "HIGH",
                "The vendor on the invoice does not match the vendor on the purchase order."));
        }

        if (!string.IsNullOrWhiteSpace(expectation.InvoiceCurrency)
            && !string.Equals(
                expectation.PurchaseOrderCurrency,
                expectation.InvoiceCurrency,
                StringComparison.OrdinalIgnoreCase))
        {
            discrepancies.Add(new InvoiceDiscrepancyDraft(
                "CURRENCY",
                expectation.PurchaseOrderCurrency,
                expectation.InvoiceCurrency,
                "HIGH",
                "The invoice currency differs from the purchase order currency."));
        }

        decimal expectedSubtotal = 0m;
        decimal expectedTax = 0m;

        foreach (var line in expectation.Lines)
        {
            var accepted = Math.Max(line.AcceptedQuantity, 0m);
            var discountShare = line.OrderedQuantity <= 0
                ? 0m
                : line.OrderedDiscount * (accepted / line.OrderedQuantity);
            var net = (accepted * line.OrderedUnitPrice) - discountShare;
            var tax = net * (line.OrderedTaxRate / 100m);

            expectedSubtotal += net;
            expectedTax += tax;

            var quantityOrPriceExplainsTotal = line.InvoicedQuantity > accepted + rules.Quantity
                || Math.Abs(line.InvoicedUnitPrice - line.OrderedUnitPrice) > rules.Price;

            if (line.InvoicedQuantity > accepted + rules.Quantity)
            {
                discrepancies.Add(new InvoiceDiscrepancyDraft(
                    "QUANTITY",
                    $"{accepted:0.###} accepted",
                    $"{line.InvoicedQuantity:0.###} invoiced",
                    "HIGH",
                    $"{line.Description}: the invoice bills more than the quantity accepted into stock."));
            }

            if (Math.Abs(line.InvoicedUnitPrice - line.OrderedUnitPrice) > rules.Price)
            {
                discrepancies.Add(new InvoiceDiscrepancyDraft(
                    "PRICE",
                    line.OrderedUnitPrice.ToString("0.00"),
                    line.InvoicedUnitPrice.ToString("0.00"),
                    "MEDIUM",
                    $"{line.Description}: the invoiced unit price differs from the ordered unit price."));
            }

            if (Math.Abs(line.InvoicedTaxRate - line.OrderedTaxRate) > rules.TaxRate)
            {
                discrepancies.Add(new InvoiceDiscrepancyDraft(
                    "TAX",
                    $"{line.OrderedTaxRate:0.##}%",
                    $"{line.InvoicedTaxRate:0.##}%",
                    "LOW",
                    $"{line.Description}: the invoiced tax rate differs from the ordered tax rate."));
            }

            // The header subtotal/total checks below report the money difference; a line
            // total only adds information when quantity and price already agree.
            if (!quantityOrPriceExplainsTotal
                && Math.Abs(line.InvoicedLineTotal - (net + tax)) > rules.Amount)
            {
                discrepancies.Add(new InvoiceDiscrepancyDraft(
                    "TOTAL",
                    (net + tax).ToString("0.00"),
                    line.InvoicedLineTotal.ToString("0.00"),
                    "MEDIUM",
                    $"{line.Description}: the invoiced line total does not match the accepted quantity at the ordered price."));
            }
        }

        if (Math.Abs(expectation.InvoiceSubtotal - expectedSubtotal) > rules.Amount)
        {
            discrepancies.Add(new InvoiceDiscrepancyDraft(
                "TOTAL",
                expectedSubtotal.ToString("0.00"),
                expectation.InvoiceSubtotal.ToString("0.00"),
                "HIGH",
                "The invoice subtotal does not match the accepted goods at the ordered prices."));
        }

        if (Math.Abs(expectation.InvoiceTaxTotal - expectedTax) > rules.Amount)
        {
            discrepancies.Add(new InvoiceDiscrepancyDraft(
                "TAX",
                expectedTax.ToString("0.00"),
                expectation.InvoiceTaxTotal.ToString("0.00"),
                "MEDIUM",
                "The invoice tax total does not match the tax calculated from the accepted goods."));
        }

        var expectedGrandTotal = expectedSubtotal + expectedTax - expectation.InvoiceDiscountTotal;

        if (Math.Abs(expectation.InvoiceGrandTotal - expectedGrandTotal) > rules.Amount)
        {
            discrepancies.Add(new InvoiceDiscrepancyDraft(
                "TOTAL",
                expectedGrandTotal.ToString("0.00"),
                expectation.InvoiceGrandTotal.ToString("0.00"),
                "HIGH",
                "The invoice grand total does not match the value of the accepted goods."));
        }

        return new InvoiceMatchingOutcome(
            discrepancies.Count == 0,
            Math.Round(expectedSubtotal, 2),
            Math.Round(expectedTax, 2),
            Math.Round(expectedGrandTotal, 2),
            discrepancies);
    }
}
