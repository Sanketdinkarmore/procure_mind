using FluentValidation;

namespace ProcureMind.Application.Procurement;

public class SelectVendorRequestValidator : AbstractValidator<SelectVendorRequest>
{
    public SelectVendorRequestValidator()
    {
        RuleFor(x => x.QuotationId).NotEmpty();
        RuleFor(x => x.DecisionReason)
            .NotEmpty()
            .WithMessage("Record why this vendor was selected.")
            .MinimumLength(10)
            .WithMessage("The decision explanation must be at least 10 characters.")
            .MaximumLength(2000);
    }
}
