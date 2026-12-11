using FluentValidation;

namespace ProcureMind.Application.Procurement;

/// <summary>
/// A reviewed (and possibly corrected) extraction. Null header values keep the
/// existing quotation value; line items replace the quotation's items entirely and
/// totals are always recalculated on the server.
/// </summary>
public record ApplyQuotationExtractionRequest(
    string? QuotationNumber,
    DateOnly? QuotationDate,
    DateOnly? ExpiryDate,
    string? CurrencyCode,
    int? DeliveryDays,
    int? WarrantyMonths,
    string? PaymentTerms,
    IReadOnlyList<QuotationItemRequest> Items);

public class ApplyQuotationExtractionRequestValidator
    : AbstractValidator<ApplyQuotationExtractionRequest>
{
    public ApplyQuotationExtractionRequestValidator()
    {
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
