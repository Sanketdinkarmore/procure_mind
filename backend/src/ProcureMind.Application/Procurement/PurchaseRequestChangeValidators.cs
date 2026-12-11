using FluentValidation;

namespace ProcureMind.Application.Procurement;

public class RequestChangesRequestValidator : AbstractValidator<RequestChangesRequest>
{
    public RequestChangesRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("Explain what the requester should change.")
            .MaximumLength(2000);
    }
}
