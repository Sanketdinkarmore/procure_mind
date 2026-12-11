using FluentValidation;
using ProcureMind.Domain.Identity;

namespace ProcureMind.Application.Procurement;

public class ApprovalRuleStepInputValidator : AbstractValidator<ApprovalRuleStepInput>
{
    public ApprovalRuleStepInputValidator()
    {
        RuleFor(x => x.StepNumber).GreaterThan(0);
        RuleFor(x => x.RequiredRole)
            .NotEmpty()
            .Must(role => RoleNames.All.Contains(role))
            .WithMessage($"Required role must be one of: {string.Join(", ", RoleNames.All)}.");
        RuleFor(x => x.MaximumApproverAmount).GreaterThanOrEqualTo(0).When(x => x.MaximumApproverAmount.HasValue);
    }
}

internal static class ApprovalRuleStepRules
{
    public static bool HaveSequentialSteps(IReadOnlyList<ApprovalRuleStepInput> steps)
    {
        if (steps.Count == 0)
        {
            return false;
        }

        var numbers = steps.Select(step => step.StepNumber).OrderBy(number => number).ToList();
        return numbers.SequenceEqual(Enumerable.Range(1, numbers.Count));
    }
}

public class CreateApprovalRuleRequestValidator : AbstractValidator<CreateApprovalRuleRequest>
{
    public CreateApprovalRuleRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MinimumAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaximumAmount)
            .GreaterThanOrEqualTo(x => x.MinimumAmount)
            .When(x => x.MaximumAmount.HasValue);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.Priority).GreaterThan(0);
        RuleFor(x => x.Steps).NotEmpty();
        RuleFor(x => x.Steps)
            .Must(ApprovalRuleStepRules.HaveSequentialSteps)
            .WithMessage("Approval steps must be numbered sequentially starting at 1.");
        RuleForEach(x => x.Steps).SetValidator(new ApprovalRuleStepInputValidator());
    }
}

public class UpdateApprovalRuleRequestValidator : AbstractValidator<UpdateApprovalRuleRequest>
{
    public UpdateApprovalRuleRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MinimumAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaximumAmount)
            .GreaterThanOrEqualTo(x => x.MinimumAmount)
            .When(x => x.MaximumAmount.HasValue);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.Priority).GreaterThan(0);
        RuleFor(x => x.Steps).NotEmpty();
        RuleFor(x => x.Steps)
            .Must(ApprovalRuleStepRules.HaveSequentialSteps)
            .WithMessage("Approval steps must be numbered sequentially starting at 1.");
        RuleForEach(x => x.Steps).SetValidator(new ApprovalRuleStepInputValidator());
    }
}
