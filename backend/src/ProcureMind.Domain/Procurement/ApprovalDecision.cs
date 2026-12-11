using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class ApprovalDecision : EntityBase
{
    public Guid ApprovalInstanceId { get; set; }

    public Guid ApproverUserId { get; set; }

    /// <summary>Set when the decision was taken under an active delegation.</summary>
    public Guid? OnBehalfOfUserId { get; set; }

    public int StepNumber { get; set; }

    public ApprovalDecisionType Decision { get; set; }

    public string? Comments { get; set; }

    public DateTime DecidedAtUtc { get; set; } = DateTime.UtcNow;
}
