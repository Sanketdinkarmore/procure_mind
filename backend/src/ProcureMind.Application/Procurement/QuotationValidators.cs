using FluentValidation;

namespace ProcureMind.Application.Procurement;

public class QuotationItemRequestValidator : AbstractValidator<QuotationItemRequest>
{
    public QuotationItemRequestValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxRate).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0);
    }
}

public class CreateQuotationRequestValidator : AbstractValidator<CreateQuotationRequest>
{
    public CreateQuotationRequestValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.QuotationNumber).MaximumLength(40);
        RuleFor(x => x.CurrencyCode)
            .Length(3)
            .When(x => !string.IsNullOrWhiteSpace(x.CurrencyCode));
        RuleFor(x => x.DeliveryDays).GreaterThanOrEqualTo(0).When(x => x.DeliveryDays.HasValue);
        RuleFor(x => x.WarrantyMonths).GreaterThanOrEqualTo(0).When(x => x.WarrantyMonths.HasValue);
        RuleFor(x => x.PaymentTerms).MaximumLength(100);
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).SetValidator(new QuotationItemRequestValidator());
    }
}
