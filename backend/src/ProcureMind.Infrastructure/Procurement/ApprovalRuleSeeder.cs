using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Seeds the sample approval bands from the PRD as configuration rows,
/// never as hardcoded business rules.
/// </summary>
public static class ApprovalRuleSeeder
{
    public static async Task SeedAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("ApprovalRuleSeeder");
        var dbContext = provider.GetRequiredService<ProcureMindDbContext>();

        if (await dbContext.ApprovalRules.AnyAsync(cancellationToken))
        {
            return;
        }

        dbContext.ApprovalRules.AddRange(
            new ApprovalRule
            {
                Name = "Standard — up to 25,000",
                MinimumAmount = 0m,
                MaximumAmount = 25_000m,
                CurrencyCode = "INR",
                Priority = 1,
                IsActive = true,
                Steps =
                [
                    new ApprovalRuleStep
                    {
                        StepNumber = 1,
                        RequiredRole = RoleNames.DepartmentManager
                    }
                ]
            },
            new ApprovalRule
            {
                Name = "Elevated — 25,001 to 1,00,000",
                MinimumAmount = 25_000.01m,
                MaximumAmount = 100_000m,
                CurrencyCode = "INR",
                Priority = 2,
                IsActive = true,
                Steps =
                [
                    new ApprovalRuleStep
                    {
                        StepNumber = 1,
                        RequiredRole = RoleNames.DepartmentManager
                    },
                    new ApprovalRuleStep
                    {
                        StepNumber = 2,
                        RequiredRole = RoleNames.Admin
                    }
                ]
            },
            new ApprovalRule
            {
                Name = "High value — above 1,00,000",
                MinimumAmount = 100_000.01m,
                MaximumAmount = null,
                CurrencyCode = "INR",
                Priority = 3,
                IsActive = true,
                Steps =
                [
                    new ApprovalRuleStep
                    {
                        StepNumber = 1,
                        RequiredRole = RoleNames.DepartmentManager
                    },
                    new ApprovalRuleStep
                    {
                        StepNumber = 2,
                        RequiredRole = RoleNames.Admin
                    },
                    new ApprovalRuleStep
                    {
                        StepNumber = 3,
                        RequiredRole = RoleNames.Admin
                    }
                ]
            });

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded default approval rules");
    }
}
