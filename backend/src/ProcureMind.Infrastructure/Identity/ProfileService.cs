using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Auth;
using ProcureMind.Application.Common;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Identity;

/// <summary>Self-service profile: own details, password and email preferences.</summary>
public sealed class ProfileService : IProfileService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUser _currentUser;

    public ProfileService(
        ProcureMindDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<UserProfileViewDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(cancellationToken);
        return await MapAsync(user);
    }

    public async Task<UserProfileViewDto> UpdateAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(cancellationToken);

        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();

        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
        {
            throw new AppException("First name and last name are required.", 400);
        }

        user.FirstName = firstName;
        user.LastName = lastName;
        user.NotifyApprovalEmails = request.NotifyApprovalEmails;
        user.NotifyOverdueEmails = request.NotifyOverdueEmails;
        user.NotifyDailyDigest = request.NotifyDailyDigest;
        user.UpdatedAtUtc = DateTime.UtcNow;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new AppException(FirstError(result), 400);
        }

        return await MapAsync(user);
    }

    public async Task ChangePasswordAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
        {
            throw new AppException("Enter your current password.", 400);
        }

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
        {
            throw new AppException("The new password must be at least 8 characters.", 400);
        }

        var result = await _userManager.ChangePasswordAsync(
            user, request.CurrentPassword, request.NewPassword);

        if (!result.Succeeded)
        {
            throw new AppException(FirstError(result), 400);
        }
    }

    private async Task<ApplicationUser> RequireUserAsync(CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new AppException("Authenticated user id was not found in the token.", 401);

        return await _dbContext.Users
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken)
            ?? throw new AppException("Authenticated user was not found.", 404);
    }

    private async Task<UserProfileViewDto> MapAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var departmentName = user.DepartmentId is { } departmentId
            ? await _dbContext.Departments
                .AsNoTracking()
                .Where(department => department.Id == departmentId)
                .Select(department => department.Name)
                .SingleOrDefaultAsync()
            : null;

        return new UserProfileViewDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FirstName,
            user.LastName,
            user.DepartmentId,
            departmentName,
            roles.OrderBy(role => role).ToList(),
            user.NotifyApprovalEmails,
            user.NotifyOverdueEmails,
            user.NotifyDailyDigest);
    }

    private static string FirstError(IdentityResult result) =>
        result.Errors.FirstOrDefault()?.Description ?? "The change was rejected.";
}
