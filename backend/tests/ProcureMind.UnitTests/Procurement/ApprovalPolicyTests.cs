using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class ApprovalPolicyTests
{
    private static readonly Guid RequesterId = Guid.NewGuid();
    private static readonly Guid DepartmentId = Guid.NewGuid();
    private static readonly Guid ApproverId = Guid.NewGuid();

    private static ApprovalDecisionContext Context(
        string requiredRole = RoleNames.DepartmentManager,
        Guid? approverId = null,
        Guid? approverDepartmentId = null,
        decimal amount = 10_000m,
        decimal? maximumApproverAmount = null,
        PurchaseRequestStatus requestStatus = PurchaseRequestStatus.PendingApproval,
        ApprovalInstanceStatus instanceStatus = ApprovalInstanceStatus.Pending,
        IReadOnlyList<string>? approverRoles = null) =>
        new(
            approverId ?? ApproverId,
            approverRoles ?? [requiredRole],
            approverDepartmentId ?? DepartmentId,
            RequesterId,
            DepartmentId,
            amount,
            requiredRole,
            1,
            1,
            maximumApproverAmount,
            requestStatus,
            instanceStatus);

    [Fact]
    public void Manager_in_the_owning_department_can_approve()
    {
        ApprovalPolicy.EnsureCanDecide(Context());
    }

    [Fact]
    public void Requester_cannot_approve_their_own_request()
    {
        var exception = Assert.Throws<AppException>(
            () => ApprovalPolicy.EnsureCanDecide(Context(approverId: RequesterId)));

        Assert.Equal(403, exception.StatusCode);
        Assert.Contains("own purchase request", exception.Message);
    }

    [Fact]
    public void Approver_without_the_required_role_is_rejected()
    {
        var exception = Assert.Throws<AppException>(
            () => ApprovalPolicy.EnsureCanDecide(Context(approverRoles: [RoleNames.Requester])));

        Assert.Equal(403, exception.StatusCode);
        Assert.Contains(RoleNames.DepartmentManager, exception.Message);
    }

    [Fact]
    public void Manager_from_another_department_is_rejected()
    {
        var exception = Assert.Throws<AppException>(
            () => ApprovalPolicy.EnsureCanDecide(Context(approverDepartmentId: Guid.NewGuid())));

        Assert.Equal(403, exception.StatusCode);
        Assert.Contains("own department", exception.Message);
    }

    [Fact]
    public void Approver_amount_limit_is_enforced()
    {
        var exception = Assert.Throws<AppException>(
            () => ApprovalPolicy.EnsureCanDecide(Context(amount: 30_000m, maximumApproverAmount: 25_000m)));

        Assert.Equal(403, exception.StatusCode);
        Assert.Contains("approval limit", exception.Message);
    }

    [Fact]
    public void Admin_step_is_not_restricted_to_a_single_department()
    {
        ApprovalPolicy.EnsureCanDecide(Context(
            requiredRole: RoleNames.Admin,
            approverDepartmentId: Guid.NewGuid()));
    }

    [Fact]
    public void Decision_on_a_closed_instance_is_rejected()
    {
        var exception = Assert.Throws<AppException>(() => ApprovalPolicy.EnsureCanDecide(
            Context(instanceStatus: ApprovalInstanceStatus.Approved)));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public void Decision_on_a_request_that_is_not_pending_approval_is_rejected()
    {
        var exception = Assert.Throws<AppException>(() => ApprovalPolicy.EnsureCanDecide(
            Context(requestStatus: PurchaseRequestStatus.Approved)));

        Assert.Equal(409, exception.StatusCode);
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 3, false)]
    [InlineData(3, 3, true)]
    public void IsFinalStep_reflects_the_workflow_position(int current, int total, bool expected)
    {
        Assert.Equal(expected, ApprovalPolicy.IsFinalStep(current, total));
    }
}
