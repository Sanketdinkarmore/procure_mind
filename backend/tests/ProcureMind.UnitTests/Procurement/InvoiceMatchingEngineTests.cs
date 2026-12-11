using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class InvoiceMatchingEngineTests
{
    private static readonly Guid VendorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OrderId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static InvoiceMatchingExpectation Expectation(
        decimal invoicedQuantity = 10m,
        decimal invoicedUnitPrice = 18000m,
        decimal invoicedTaxRate = 18m,
        decimal invoiceSubtotal = 180000m,
        decimal invoiceTax = 32400m,
        decimal invoiceDiscount = 0m,
        decimal invoiceGrandTotal = 212400m,
        Guid? invoicePurchaseOrderId = null,
        Guid? invoiceVendorId = null,
        string invoiceCurrency = "INR") =>
        new(
            VendorId,
            invoiceVendorId ?? VendorId,
            OrderId,
            invoicePurchaseOrderId ?? OrderId,
            "INR",
            invoiceCurrency,
            invoiceSubtotal,
            invoiceTax,
            invoiceDiscount,
            invoiceGrandTotal,
            new[]
            {
                new InvoiceMatchingLine(
                    "Monitor",
                    OrderedQuantity: 10m,
                    AcceptedQuantity: 10m,
                    OrderedUnitPrice: 18000m,
                    OrderedTaxRate: 18m,
                    OrderedDiscount: 0m,
                    InvoicedQuantity: invoicedQuantity,
                    InvoicedUnitPrice: invoicedUnitPrice,
                    InvoicedTaxRate: invoicedTaxRate,
                    InvoicedLineTotal: invoiceSubtotal + invoiceTax)
            });

    [Fact]
    public void A_clean_three_way_match_passes()
    {
        var outcome = InvoiceMatchingEngine.Match(Expectation());

        Assert.True(outcome.Matched);
        Assert.Empty(outcome.Discrepancies);
        Assert.Equal(180000m, outcome.ExpectedSubtotal);
        Assert.Equal(32400m, outcome.ExpectedTaxTotal);
        Assert.Equal(212400m, outcome.ExpectedGrandTotal);
    }

    [Fact]
    public void Invoicing_more_than_was_accepted_is_a_quantity_discrepancy()
    {
        var outcome = InvoiceMatchingEngine.Match(Expectation(
            invoicedQuantity: 12m,
            invoiceSubtotal: 216000m,
            invoiceTax: 38880m,
            invoiceGrandTotal: 254880m));

        Assert.False(outcome.Matched);
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "QUANTITY");
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "TOTAL");
    }

    [Fact]
    public void A_different_unit_price_is_a_price_discrepancy()
    {
        var outcome = InvoiceMatchingEngine.Match(Expectation(
            invoicedUnitPrice: 18500m,
            invoiceSubtotal: 185000m,
            invoiceTax: 33300m,
            invoiceGrandTotal: 218300m));

        Assert.False(outcome.Matched);
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "PRICE");
    }

    [Fact]
    public void A_wrong_tax_rate_is_a_tax_discrepancy()
    {
        var outcome = InvoiceMatchingEngine.Match(Expectation(
            invoicedTaxRate: 12m,
            invoiceTax: 21600m,
            invoiceGrandTotal: 201600m));

        Assert.False(outcome.Matched);
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "TAX");
    }

    [Fact]
    public void A_total_that_does_not_match_the_accepted_goods_is_flagged()
    {
        var outcome = InvoiceMatchingEngine.Match(Expectation(
            invoiceSubtotal: 190000m,
            invoiceTax: 34200m,
            invoiceGrandTotal: 224200m));

        Assert.False(outcome.Matched);
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "TOTAL");
    }

    [Fact]
    public void Partial_deliveries_only_expect_the_accepted_quantity()
    {
        var partial = Expectation(
            invoiceSubtotal: 90000m,
            invoiceTax: 16200m,
            invoiceGrandTotal: 106200m) with
        {
            Lines = new[]
            {
                new InvoiceMatchingLine(
                    "Monitor",
                    OrderedQuantity: 10m,
                    AcceptedQuantity: 5m,
                    OrderedUnitPrice: 18000m,
                    OrderedTaxRate: 18m,
                    OrderedDiscount: 0m,
                    InvoicedQuantity: 5m,
                    InvoicedUnitPrice: 18000m,
                    InvoicedTaxRate: 18m,
                    InvoicedLineTotal: 106200m)
            }
        };

        var outcome = InvoiceMatchingEngine.Match(partial);

        Assert.True(outcome.Matched);
        Assert.Equal(90000m, outcome.ExpectedSubtotal);
    }

    [Fact]
    public void An_invoice_without_a_purchase_order_is_a_reference_discrepancy()
    {
        var expectation = Expectation() with
        {
            PurchaseOrderId = null,
            InvoicePurchaseOrderId = null
        };

        var outcome = InvoiceMatchingEngine.Match(expectation);

        Assert.False(outcome.Matched);
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "REFERENCE");
    }

    [Fact]
    public void A_different_vendor_or_currency_is_a_high_severity_discrepancy()
    {
        var outcome = InvoiceMatchingEngine.Match(Expectation(
            invoiceVendorId: Guid.NewGuid(),
            invoiceCurrency: "USD"));

        Assert.False(outcome.Matched);
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "VENDOR");
        Assert.Contains(outcome.Discrepancies, discrepancy => discrepancy.Type == "CURRENCY");
        Assert.All(
            outcome.Discrepancies.Where(discrepancy =>
                discrepancy.Type is "VENDOR" or "CURRENCY"),
            discrepancy => Assert.Equal("HIGH", discrepancy.Severity));
    }

    [Fact]
    public void Tolerances_can_absorb_small_rounding_differences()
    {
        var outcome = InvoiceMatchingEngine.Match(
            Expectation(
                invoiceSubtotal: 180000.50m,
                invoiceTax: 32400.09m,
                invoiceGrandTotal: 212400.59m),
            new InvoiceMatchingTolerances(Amount: 1m));

        Assert.True(outcome.Matched);
    }
}
