using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.IntegrationTests.Invoices;

/// <summary>
/// Payables aging totals must stay per currency: a USD invoice and an INR invoice cannot be
/// added into one figure.
/// </summary>
public class InvoiceAgingCurrencyTests : IClassFixture<InvoiceWorkflowFixture>
{
    private readonly InvoiceWorkflowFixture _fixture;

    public InvoiceAgingCurrencyTests(InvoiceWorkflowFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Aging_reports_separate_totals_for_each_currency()
    {
        var invoiceDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-45);
        var number = _fixture.NewInvoiceNumber();

        await _fixture.SeedInvoiceAsync(new Invoice
        {
            InvoiceNumber = number,
            NormalizedInvoiceNumber = number.Replace("-", string.Empty, StringComparison.Ordinal),
            VendorId = _fixture.VendorId,
            PurchaseOrderId = _fixture.PurchaseOrderId,
            OriginalFileName = "usd-invoice.txt",
            StorageKey = "integration/usd-invoice.txt",
            ContentType = "text/plain",
            FileSize = 5,
            InvoiceDate = invoiceDate,
            CurrencyCode = "USD",
            Subtotal = 500m,
            GrandTotal = 500m,
            Status = InvoiceStatus.ApprovedForPayment,
            UploadedByUserId = _fixture.AdminUserId
        });

        var aging = await _fixture.Invoices.GetAgingAsync(new InvoiceAgingQuery());

        var usd = aging.Currencies.Single(currency => currency.CurrencyCode == "USD");
        Assert.Equal(500m, usd.TotalOutstanding);
        Assert.Equal(500m, usd.TotalOverdue);
        Assert.Equal(1, usd.OverdueCount);
        Assert.Equal(500m, usd.BucketTotals["8-30"]);

        // The fixture's own open invoice is in INR, and must not absorb the USD amount.
        var inr = aging.Currencies.Single(currency => currency.CurrencyCode == "INR");
        Assert.Equal(300m, inr.TotalOutstanding);
        Assert.Equal(0m, inr.TotalOverdue);

        Assert.DoesNotContain(aging.Currencies, currency => currency.TotalOutstanding == 800m);
    }
}
