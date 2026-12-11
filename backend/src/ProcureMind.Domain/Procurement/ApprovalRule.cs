using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class ApprovalRule : EntityBase
{
    public string Name { get; set; } = string.Empty;

    public decimal MinimumAmount { get; set; }

    public decimal? MaximumAmount { get; set; }

    public string CurrencyCode { get; set; } = "INR";

    public bool IsActive { get; set; } = true;

    public int Priority { get; set; }

    public List<ApprovalRuleStep> Steps { get; set; } = [];
}
