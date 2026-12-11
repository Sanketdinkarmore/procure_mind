using ProcureMind.Application.Common;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record ApprovalDecisionContext(
    Guid ApproverUserId,
    IReadOnlyList<string> ApproverRoles,
    Guid? ApproverDepartmentId,
    Guid RequesterUserId,
    Guid RequestDepartmentId,
    decimal RequestAmount,
    string RequiredRole,
    int CurrentStep,
    int TotalSteps,
    decimal? MaximumApproverAmount,
    PurchaseRequestStatus RequestStatus,
    ApprovalInstanceStatus InstanceStatus);

/// <summary>
/// Deterministic authorization rules for approving a purchase request.
/// The API layer must never be the only place these are enforced.
/// </summary>
public static class ApprovalPolicy
{
    public static void EnsureCanDecide(ApprovalDecisionContext context)
    {
        if (context.InstanceStatus != ApprovalInstanceStatus.Pending)
        {
            throw new AppException("Approval for this purchase request is no longer pending.", 409);
        }

        if (context.RequestStatus != PurchaseRequestStatus.PendingApproval)
        {
            throw new AppException("This purchase request is not awaiting approval.", 409);
        }

        if (context.ApproverUserId == context.RequesterUserId)
        {
            throw new AppException("You cannot approve your own purchase request.", 403);
        }

        if (!context.ApproverRoles.Contains(context.RequiredRole, StringComparer.OrdinalIgnoreCase))
        {
            throw new AppException($"This approval step requires the {context.RequiredRole} role.", 403);
        }

        if (string.Equals(context.RequiredRole, RoleNames.DepartmentManager, StringComparison.OrdinalIgnoreCase)
            && context.ApproverDepartmentId != context.RequestDepartmentId)
        {
            throw new AppException("You can only approve purchase requests from your own department.", 403);
        }

        if (context.MaximumApproverAmount is decimal limit && context.RequestAmount > limit)
        {
            throw new AppException(
                $"This purchase request exceeds your approval limit of {limit:N2}.", 403);
        }
    }

    public static bool IsFinalStep(int currentStep, int totalSteps) => currentStep >= totalSteps;
}
