using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class ApprovalInstance : EntityBase
{
    public Guid PurchaseRequestId { get; set; }

    public Guid ApprovalRuleId { get; set; }

    public int CurrentStep { get; set; } = 1;

    public ApprovalInstanceStatus Status { get; set; } = ApprovalInstanceStatus.Pending;

    public DateTime? CompletedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public List<ApprovalInstanceStep> Steps { get; set; } = [];

    public List<ApprovalDecision> Decisions { get; set; } = [];
}
