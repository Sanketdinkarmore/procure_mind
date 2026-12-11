using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// Lets one approver act for another for a bounded date range (leave, travel, handover).
/// Delegation never widens a role: the delegate must already hold the role the step needs.
/// </summary>
public class ApprovalDelegation : EntityBase
{
    public Guid DelegatorUserId { get; set; }

    public Guid DelegateUserId { get; set; }

    /// <summary>Optional role the delegation is limited to; null means any role the delegator holds.</summary>
    public string? Role { get; set; }

    public DateOnly StartsOn { get; set; }

    public DateOnly EndsOn { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Reason { get; set; }

    public Guid? CreatedByUserId { get; set; }
}
