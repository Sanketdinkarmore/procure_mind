using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class QuotationValidatorsTests
{
    private static CreateQuotationRequest ValidRequest() =>
        new(
            VendorId: Guid.NewGuid(),
            QuotationNumber: "Q-1",
            QuotationDate: DateOnly.FromDateTime(DateTime.UtcNow),
            ExpiryDate: null,
            CurrencyCode: "INR",
            Subtotal: null,
            TaxTotal: null,
            DiscountTotal: null,
            GrandTotal: null,
            DeliveryDays: 7,
            WarrantyMonths: 12,
            PaymentTerms: "Net 30",
            Items:
            [
                new QuotationItemRequest("Widget", 2m, 100m, 18m, 0m)
            ]);

    [Fact]
    public void Valid_request_passes()
    {
        var validator = new CreateQuotationRequestValidator();
        var result = validator.Validate(ValidRequest());
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Empty_vendor_fails()
    {
        var validator = new CreateQuotationRequestValidator();
        var request = ValidRequest() with { VendorId = Guid.Empty };
        var result = validator.Validate(request);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == "VendorId");
    }

    [Fact]
    public void No_items_fails()
    {
        var validator = new CreateQuotationRequestValidator();
        var request = ValidRequest() with { Items = Array.Empty<QuotationItemRequest>() };
        var result = validator.Validate(request);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Item_with_zero_quantity_fails()
    {
        var validator = new CreateQuotationRequestValidator();
        var request = ValidRequest() with
        {
            Items = [new QuotationItemRequest("Widget", 0m, 100m)]
        };
        var result = validator.Validate(request);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Item_with_empty_description_fails()
    {
        var validator = new CreateQuotationRequestValidator();
        var request = ValidRequest() with
        {
            Items = [new QuotationItemRequest("", 1m, 100m)]
        };
        var result = validator.Validate(request);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Negative_discount_fails()
    {
        var validator = new CreateQuotationRequestValidator();
        var request = ValidRequest() with
        {
            Items = [new QuotationItemRequest("Widget", 1m, 100m, 0m, -5m)]
        };
        var result = validator.Validate(request);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Invalid_currency_length_fails()
    {
        var validator = new CreateQuotationRequestValidator();
        var request = ValidRequest() with { CurrencyCode = "IN" };
        var result = validator.Validate(request);
        Assert.False(result.IsValid);
    }
}
