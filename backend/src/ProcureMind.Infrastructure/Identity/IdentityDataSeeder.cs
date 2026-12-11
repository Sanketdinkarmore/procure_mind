using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Auth;
using ProcureMind.Domain.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Identity;

public static class IdentityDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("IdentityDataSeeder");
        var dbContext = provider.GetRequiredService<ProcureMindDbContext>();
        var roleManager = provider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var adminOptions = provider.GetRequiredService<IOptions<AdminBootstrapOptions>>().Value;

        await dbContext.Database.MigrateAsync(cancellationToken);

        foreach (var roleName in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new ApplicationRole(roleName));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to create role '{roleName}': {string.Join("; ", result.Errors.Select(e => e.Description))}");
                }

                logger.LogInformation("Created role {RoleName}", roleName);
            }
        }

        if (string.IsNullOrWhiteSpace(adminOptions.Email) || string.IsNullOrWhiteSpace(adminOptions.Password))
        {
            logger.LogWarning(
                "Admin bootstrap skipped. Set AdminBootstrap__Email and AdminBootstrap__Password to create the first admin.");
            return;
        }

        var existingAdmin = await userManager.FindByEmailAsync(adminOptions.Email);
        if (existingAdmin is not null)
        {
            logger.LogInformation("Admin user already exists for {Email}", adminOptions.Email);
            return;
        }

        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = adminOptions.Email,
            Email = adminOptions.Email,
            EmailConfirmed = true,
            FirstName = adminOptions.FirstName,
            LastName = adminOptions.LastName,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var createResult = await userManager.CreateAsync(admin, adminOptions.Password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to bootstrap admin: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
        }

        var roleResult = await userManager.AddToRoleAsync(admin, RoleNames.Admin);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to assign Admin role: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
        }

        logger.LogInformation("Bootstrapped administrator account for {Email}", adminOptions.Email);
    }
}
