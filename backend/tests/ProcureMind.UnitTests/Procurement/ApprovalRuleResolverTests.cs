using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class ApprovalRuleResolverTests
{
    private static readonly IReadOnlyList<ApprovalRule> Rules =
    [
        new()
        {
            Name = "Standard",
            MinimumAmount = 0m,
            MaximumAmount = 25_000m,
            CurrencyCode = "INR",
            Priority = 1,
            IsActive = true,
            Steps = [new ApprovalRuleStep { StepNumber = 1, RequiredRole = RoleNames.DepartmentManager }]
        },
        new()
        {
            Name = "Elevated",
            MinimumAmount = 25_000.01m,
            MaximumAmount = 100_000m,
            CurrencyCode = "INR",
            Priority = 2,
            IsActive = true,
            Steps =
            [
                new ApprovalRuleStep { StepNumber = 1, RequiredRole = RoleNames.DepartmentManager },
                new ApprovalRuleStep { StepNumber = 2, RequiredRole = RoleNames.Admin }
            ]
        },
        new()
        {
            Name = "High value",
            MinimumAmount = 100_000.01m,
            MaximumAmount = null,
            CurrencyCode = "INR",
            Priority = 3,
            IsActive = true,
            Steps =
            [
                new ApprovalRuleStep { StepNumber = 1, RequiredRole = RoleNames.DepartmentManager },
                new ApprovalRuleStep { StepNumber = 2, RequiredRole = RoleNames.Admin },
                new ApprovalRuleStep { StepNumber = 3, RequiredRole = RoleNames.Admin }
            ]
        }
    ];

    [Theory]
    [InlineData(25_000, "Standard", 1)]
    [InlineData(25_001, "Elevated", 2)]
    [InlineData(100_000, "Elevated", 2)]
    [InlineData(100_001, "High value", 3)]
    [InlineData(1_500_000, "High value", 3)]
    public void Resolve_selects_the_rule_for_the_amount_band(
        decimal amount,
        string expectedRule,
        int expectedSteps)
    {
        var rule = ApprovalRuleResolver.Resolve(Rules, amount, "INR");

        Assert.NotNull(rule);
        Assert.Equal(expectedRule, rule!.Name);
        Assert.Equal(expectedSteps, rule.Steps.Count);
    }

    [Fact]
    public void Resolve_returns_null_for_a_currency_without_rules()
    {
        Assert.Null(ApprovalRuleResolver.Resolve(Rules, 10_000m, "USD"));
    }

    [Fact]
    public void Resolve_ignores_inactive_rules()
    {
        var inactive = new ApprovalRule
        {
            Name = "Inactive",
            MinimumAmount = 0m,
            MaximumAmount = null,
            CurrencyCode = "INR",
            Priority = 0,
            IsActive = false
        };

        var rule = ApprovalRuleResolver.Resolve([inactive, .. Rules], 10_000m, "INR");

        Assert.Equal("Standard", rule!.Name);
    }

    [Fact]
    public void Resolve_is_case_insensitive_for_currency()
    {
        Assert.NotNull(ApprovalRuleResolver.Resolve(Rules, 10_000m, "inr"));
    }
}
