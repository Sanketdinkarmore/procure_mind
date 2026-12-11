using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public static class ApprovalRuleResolver
{
    /// <summary>
    /// Selects the active rule whose currency and amount band cover the request total.
    /// </summary>
    public static ApprovalRule? Resolve(
        IEnumerable<ApprovalRule> rules,
        decimal amount,
        string currencyCode)
    {
        var currency = currencyCode.Trim().ToUpperInvariant();

        return rules
            .Where(rule => rule.IsActive
                && string.Equals(rule.CurrencyCode, currency, StringComparison.OrdinalIgnoreCase)
                && amount >= rule.MinimumAmount
                && (rule.MaximumAmount is null || amount <= rule.MaximumAmount.Value))
            .OrderBy(rule => rule.Priority)
            .ThenBy(rule => rule.MinimumAmount)
            .FirstOrDefault();
    }
}
