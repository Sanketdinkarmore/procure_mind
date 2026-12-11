using FluentValidation;

namespace ProcureMind.Application.Procurement;

public class CreatePurchaseOrderRequestValidator : AbstractValidator<CreatePurchaseOrderRequest>
{
    public CreatePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.RfqId).NotEmpty();
        RuleFor(x => x.PaymentTerms).MaximumLength(100);
        RuleFor(x => x.TermsAndConditions).MaximumLength(4000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public class AmendPurchaseOrderRequestValidator : AbstractValidator<AmendPurchaseOrderRequest>
{
    public AmendPurchaseOrderRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty()
            .MinimumLength(10)
            .MaximumLength(500)
            .WithMessage("Record an amendment reason of at least 10 characters.");
        RuleFor(x => x.PaymentTerms).MaximumLength(100);
        RuleFor(x => x.TermsAndConditions).MaximumLength(4000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public class CancelPurchaseOrderRequestValidator : AbstractValidator<CancelPurchaseOrderRequest>
{
    public CancelPurchaseOrderRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public class ApprovePurchaseOrderRequestValidator : AbstractValidator<ApprovePurchaseOrderRequest>
{
    public ApprovePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class ClosePurchaseOrderRequestValidator : AbstractValidator<ClosePurchaseOrderRequest>
{
    public ClosePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class CreateGoodsReceiptRequestValidator : AbstractValidator<CreateGoodsReceiptRequest>
{
    public CreateGoodsReceiptRequestValidator()
    {
        RuleFor(x => x.Lines).NotEmpty().WithMessage("Record at least one receipt line.");
        RuleFor(x => x.DeliveryReference).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(1000);

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.PurchaseOrderItemId).NotEmpty();
            line.RuleFor(x => x.ReceivedQuantity).GreaterThan(0);
            line.RuleFor(x => x.DamagedQuantity).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.RejectedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}
