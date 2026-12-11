using FluentValidation;

namespace ProcureMind.Application.Procurement;

public class CreateRfqRequestValidator : AbstractValidator<CreateRfqRequest>
{
    public CreateRfqRequestValidator()
    {
        RuleFor(x => x.PurchaseRequestId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.VendorIds!)
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("The same vendor cannot be invited twice.")
            .When(x => x.VendorIds is not null);
    }
}

public class AddRfqVendorRequestValidator : AbstractValidator<AddRfqVendorRequest>
{
    public AddRfqVendorRequestValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("A reason is required when overriding an inactive vendor.")
            .When(x => x.AllowInactive);
    }
}

public class CloseRfqRequestValidator : AbstractValidator<CloseRfqRequest>
{
    public CloseRfqRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public class CancelRfqRequestValidator : AbstractValidator<CancelRfqRequest>
{
    public CancelRfqRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
