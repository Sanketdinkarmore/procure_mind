using FluentValidation;

namespace ProcureMind.Application.Procurement;

internal static class VendorRules
{
    public const int VendorCodeMaxLength = 20;

    public static bool BeAValidVendorCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return true;
        }

        return code.Length <= VendorCodeMaxLength
            && code.All(character => char.IsLetterOrDigit(character)
                || character is '-' or '_' or '/');
    }
}

public class CreateVendorRequestValidator : AbstractValidator<CreateVendorRequest>
{
    public CreateVendorRequestValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactPerson).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(200).EmailAddress();
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.Address).MaximumLength(400);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.TaxIdentifier).MaximumLength(60);
        RuleFor(x => x.PaymentTerms).MaximumLength(100);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.VendorCode)
            .MaximumLength(VendorRules.VendorCodeMaxLength)
            .Must(VendorRules.BeAValidVendorCode)
            .WithMessage("Vendor code may only contain letters, digits, '-', '_' and '/'.");
    }
}

public class UpdateVendorRequestValidator : AbstractValidator<UpdateVendorRequest>
{
    public UpdateVendorRequestValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactPerson).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(200).EmailAddress();
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.Address).MaximumLength(400);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.TaxIdentifier).MaximumLength(60);
        RuleFor(x => x.PaymentTerms).MaximumLength(100);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.VendorCode)
            .MaximumLength(VendorRules.VendorCodeMaxLength)
            .Must(VendorRules.BeAValidVendorCode)
            .WithMessage("Vendor code may only contain letters, digits, '-', '_' and '/'.");
    }
}

public class ChangeVendorStatusRequestValidator : AbstractValidator<ChangeVendorStatusRequest>
{
    public ChangeVendorStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
