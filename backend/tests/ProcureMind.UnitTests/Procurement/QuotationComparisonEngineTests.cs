using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class QuotationComparisonEngineTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    [Fact]
    public void Cheapest_complete_quotation_is_ranked_first_and_recommended()
    {
        var rfq = BuildRfq(quantity: 10);
        var cheap = BuildQuotation(18000m, quantity: 10, deliveryDays: 7, warrantyMonths: 24);
        var expensive = BuildQuotation(21000m, quantity: 10, deliveryDays: 3, warrantyMonths: 36);

        var result = QuotationComparisonEngine.Compare(
            rfq,
            [expensive, cheap],
            BuildVendors(cheap, expensive),
            Today);

        var first = result.Quotations.Single(item => item.QuotationId == cheap.Id);
        Assert.True(first.IsComparable);
        Assert.Equal(1, first.Rank);
        Assert.True(first.IsCheapest);
        Assert.Equal(cheap.Id, result.DeterministicRecommendationQuotationId);
        Assert.Contains("Lowest total", result.DeterministicRecommendationBasis);
    }

    [Fact]
    public void Missing_line_item_is_visible_and_blocks_comparability()
    {
        var rfq = BuildRfq(quantity: 10);
        var quotation = BuildQuotation(18000m, quantity: 10);
        quotation.Items.Clear();

        var result = QuotationComparisonEngine.Compare(rfq, [quotation], BuildVendors(quotation), Today);

        var column = result.Quotations.Single();
        Assert.False(column.IsComplete);
        Assert.False(column.IsComparable);
        Assert.Contains(column.MissingInformation, item => item.Contains("No quoted line"));
        Assert.Contains(result.Items.Single().Cells, cell => cell.IsMissing);
        Assert.Null(result.DeterministicRecommendationQuotationId);
    }

    [Fact]
    public void Quantity_mismatch_is_a_warning_and_blocks_comparability()
    {
        var rfq = BuildRfq(quantity: 10);
        var quotation = BuildQuotation(18000m, quantity: 12, lineTotal: 216000m);

        var result = QuotationComparisonEngine.Compare(rfq, [quotation], BuildVendors(quotation), Today);

        var column = result.Quotations.Single();
        Assert.False(column.IsComparable);
        Assert.Contains(column.Warnings, item => item.Contains("differs from the requested 10"));
        Assert.True(result.Items.Single().Cells.Single().QuantityMismatch);
    }

    [Fact]
    public void Different_currency_is_not_converted_or_compared()
    {
        var rfq = BuildRfq(quantity: 10);
        var quotation = BuildQuotation(18000m, quantity: 10);
        quotation.CurrencyCode = "USD";

        var result = QuotationComparisonEngine.Compare(rfq, [quotation], BuildVendors(quotation), Today);

        var column = result.Quotations.Single();
        Assert.False(column.IsComparable);
        Assert.Contains(column.Warnings, item => item.Contains("not converted"));
        Assert.Null(result.DeterministicRecommendationQuotationId);
    }

    [Fact]
    public void Expired_quotation_is_flagged_and_not_recommended()
    {
        var rfq = BuildRfq(quantity: 10);
        var quotation = BuildQuotation(18000m, quantity: 10);
        quotation.ExpiryDate = Today.AddDays(-1);

        var result = QuotationComparisonEngine.Compare(rfq, [quotation], BuildVendors(quotation), Today);

        var column = result.Quotations.Single();
        Assert.True(column.IsExpired);
        Assert.False(column.IsComparable);
        Assert.Contains(column.Warnings, item => item.Contains("expired"));
        Assert.Null(result.DeterministicRecommendationQuotationId);
    }

    [Fact]
    public void Grand_total_that_contradicts_line_items_is_a_warning()
    {
        var rfq = BuildRfq(quantity: 10);
        var quotation = BuildQuotation(18000m, quantity: 10);
        quotation.GrandTotal = 150000m;

        var result = QuotationComparisonEngine.Compare(rfq, [quotation], BuildVendors(quotation), Today);

        Assert.Contains(
            result.Quotations.Single().Warnings,
            item => item.Contains("differs from the line-item total"));
    }

    [Fact]
    public void Missing_terms_are_reported_per_quotation()
    {
        var rfq = BuildRfq(quantity: 10);
        var quotation = BuildQuotation(18000m, quantity: 10);
        quotation.DeliveryDays = null;
        quotation.WarrantyMonths = null;
        quotation.PaymentTerms = null;
        quotation.ExpiryDate = null;

        var result = QuotationComparisonEngine.Compare(rfq, [quotation], BuildVendors(quotation), Today);

        var missing = result.Quotations.Single().MissingInformation;
        Assert.Contains(missing, item => item.Contains("Delivery time"));
        Assert.Contains(missing, item => item.Contains("Warranty"));
        Assert.Contains(missing, item => item.Contains("Payment terms"));
        Assert.Contains(missing, item => item.Contains("expiry"));
    }

    [Fact]
    public void Invited_vendor_without_a_quotation_is_reported()
    {
        var rfq = BuildRfq(quantity: 10);
        var vendor = BuildVendor("Prime Electronics");
        rfq.Vendors.Add(new RfqVendor { RfqId = rfq.Id, VendorId = vendor.Id });

        var vendors = new Dictionary<Guid, Vendor> { [vendor.Id] = vendor };
        var result = QuotationComparisonEngine.Compare(rfq, [], vendors, Today);

        Assert.Contains(result.MissingInformation, item => item.Contains("No quotation"));
        Assert.Contains(result.MissingInformation, item => item.Contains("Prime Electronics"));
    }

    [Fact]
    public void No_quotations_means_no_deterministic_recommendation()
    {
        var rfq = BuildRfq(quantity: 10);

        var result = QuotationComparisonEngine.Compare(
            rfq,
            [],
            new Dictionary<Guid, Vendor>(),
            Today);

        Assert.Contains(
            result.MissingInformation,
            item => item.Contains("No quotations have been recorded"));
        Assert.Null(result.DeterministicRecommendationQuotationId);
    }

    [Fact]
    public void Line_items_are_matched_by_source_item_reference()
    {
        var itemId = Guid.NewGuid();
        var rfq = BuildRfq(quantity: 10, sourceItemId: itemId);
        var quotation = BuildQuotation(18000m, quantity: 10);
        quotation.Items[0].Description = "Unrelated wording";
        quotation.Items[0].MatchedPurchaseRequestItemId = itemId;

        var result = QuotationComparisonEngine.Compare(rfq, [quotation], BuildVendors(quotation), Today);

        Assert.False(result.Items.Single().Cells.Single().IsMissing);
        Assert.True(result.Quotations.Single().IsComparable);
    }

    private static Rfq BuildRfq(decimal quantity, Guid? sourceItemId = null)
    {
        var rfq = new Rfq
        {
            Id = Guid.NewGuid(),
            RfqNumber = "RFQ-TEST-1",
            CurrencyCode = "INR",
            ClosingDate = Today.AddDays(7),
            Status = RfqStatus.UnderEvaluation
        };

        var item = new RfqItem
        {
            Id = Guid.NewGuid(),
            RfqId = rfq.Id,
            SourcePurchaseRequestItemId = sourceItemId,
            Description = "27-inch QHD Monitor",
            Quantity = quantity,
            UnitOfMeasure = "EA",
            TargetUnitPrice = 18000m,
            EstimatedLineTotal = 18000m * quantity
        };

        rfq.Items.Add(item);
        return rfq;
    }

    private static Quotation BuildQuotation(
        decimal unitPrice,
        decimal quantity,
        decimal? lineTotal = null,
        int? deliveryDays = 5,
        int? warrantyMonths = 24)
    {
        var quotation = new Quotation
        {
            Id = Guid.NewGuid(),
            VendorId = Guid.NewGuid(),
            CurrencyCode = "INR",
            GrandTotal = lineTotal ?? unitPrice * quantity,
            DeliveryDays = deliveryDays,
            WarrantyMonths = warrantyMonths,
            PaymentTerms = "Net 30",
            ExpiryDate = Today.AddDays(30),
            Status = QuotationStatus.Received
        };

        quotation.Items.Add(new QuotationItem
        {
            Id = Guid.NewGuid(),
            QuotationId = quotation.Id,
            Description = "27-inch QHD Monitor",
            Quantity = quantity,
            UnitPrice = unitPrice,
            LineTotal = lineTotal ?? unitPrice * quantity
        });

        return quotation;
    }

    private static Dictionary<Guid, Vendor> BuildVendors(params Quotation[] quotations) =>
        quotations.ToDictionary(
            quotation => quotation.VendorId,
            quotation => BuildVendor($"Vendor {quotation.VendorId:N}"));

    private static Vendor BuildVendor(string name) => new()
    {
        Id = Guid.NewGuid(),
        VendorCode = "V-TEST",
        LegalName = name,
        ContactPerson = "Test",
        Email = "vendor@example.test",
        Country = "India"
    };
}
