using FluentValidation;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public class PurchaseRequestItemInputValidator : AbstractValidator<PurchaseRequestItemInput>
{
    public PurchaseRequestItemInputValidator()
    {
        RuleFor(x => x.ItemName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitOfMeasure).NotEmpty().MaximumLength(20);
        RuleFor(x => x.EstimatedUnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SpecificationsJson).MaximumLength(4000);
    }
}

public class CreatePurchaseRequestRequestValidator : AbstractValidator<CreatePurchaseRequestRequest>
{
    public CreatePurchaseRequestRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(5).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.BusinessJustification).NotEmpty().MinimumLength(10).MaximumLength(2000);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.RequestedDeliveryDate)
            .Must(date => date >= DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Requested delivery date must be today or later.");
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).SetValidator(new PurchaseRequestItemInputValidator());
    }
}

public class UpdatePurchaseRequestRequestValidator : AbstractValidator<UpdatePurchaseRequestRequest>
{
    public UpdatePurchaseRequestRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(5).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.BusinessJustification).NotEmpty().MinimumLength(10).MaximumLength(2000);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.RequestedDeliveryDate)
            .Must(date => date >= DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Requested delivery date must be today or later.");
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).SetValidator(new PurchaseRequestItemInputValidator());
    }
}

public class ApprovalDecisionRequestValidator : AbstractValidator<ApprovalDecisionRequest>
{
    public ApprovalDecisionRequestValidator()
    {
        RuleFor(x => x.Decision).IsInEnum();
        RuleFor(x => x.Comments)
            .NotEmpty()
            .WithMessage("A comment is required when rejecting or requesting changes.")
            .When(x => x.Decision != ApprovalDecisionType.Approved);
        RuleFor(x => x.Comments).MaximumLength(2000);
    }
}

public class CancelPurchaseRequestRequestValidator : AbstractValidator<CancelPurchaseRequestRequest>
{
    public CancelPurchaseRequestRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
