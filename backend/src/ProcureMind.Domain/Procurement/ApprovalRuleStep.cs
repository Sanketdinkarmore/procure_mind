using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class ApprovalRuleStep : EntityBase
{
    public Guid ApprovalRuleId { get; set; }

    public int StepNumber { get; set; }

    public string RequiredRole { get; set; } = string.Empty;

    public decimal? MaximumApproverAmount { get; set; }
}
