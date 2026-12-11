using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class ApprovalInstanceStep : EntityBase
{
    public Guid ApprovalInstanceId { get; set; }

    public int StepNumber { get; set; }

    public string RequiredRole { get; set; } = string.Empty;

    public decimal? MaximumApproverAmount { get; set; }

    /// <summary>Set when the step breached its service level, so escalation runs once.</summary>
    public DateTime? EscalatedAtUtc { get; set; }
}
