using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Application.Users;
using ProcureMind.Domain.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Identity;

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ProcureMindDbContext _dbContext;

    public UserService(UserManager<ApplicationUser> userManager, ProcureMindDbContext dbContext)
    {
        _userManager = userManager;
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await _userManager.Users
            .OrderBy(x => x.Email)
            .ToListAsync(cancellationToken);

        var result = new List<UserDto>(users.Count);
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            result.Add(Map(user, roles));
        }

        return result;
    }

    public async Task<UserDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString())
            ?? throw new AppException("User not found.", 404);

        var roles = await _userManager.GetRolesAsync(user);
        return Map(user, roles);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        ValidateRoles(request.Roles);
        await EnsureDepartmentExistsAsync(request.DepartmentId, cancellationToken);

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = request.Email,
            Email = request.Email,
            EmailConfirmed = true,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            DepartmentId = request.DepartmentId,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            throw new AppException(string.Join("; ", createResult.Errors.Select(e => e.Description)));
        }

        var roleResult = await _userManager.AddToRolesAsync(user, request.Roles.Distinct());
        if (!roleResult.Succeeded)
        {
            throw new AppException(string.Join("; ", roleResult.Errors.Select(e => e.Description)));
        }

        var roles = await _userManager.GetRolesAsync(user);
        return Map(user, roles);
    }

    public async Task<UserDto> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString())
            ?? throw new AppException("User not found.", 404);

        await EnsureDepartmentExistsAsync(request.DepartmentId, cancellationToken);

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.DepartmentId = request.DepartmentId;
        user.UpdatedAtUtc = DateTime.UtcNow;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new AppException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        var roles = await _userManager.GetRolesAsync(user);
        return Map(user, roles);
    }

    public async Task<UserDto> UpdateStatusAsync(
        Guid id,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString())
            ?? throw new AppException("User not found.", 404);

        user.IsActive = request.IsActive;
        user.UpdatedAtUtc = DateTime.UtcNow;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new AppException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        if (!request.IsActive)
        {
            var tokens = await _dbContext.RefreshTokens
                .Where(x => x.UserId == user.Id && x.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var token in tokens)
            {
                token.RevokedAtUtc = DateTime.UtcNow;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var roles = await _userManager.GetRolesAsync(user);
        return Map(user, roles);
    }

    public async Task<UserDto> UpdateRolesAsync(
        Guid id,
        UpdateUserRolesRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRoles(request.Roles);

        var user = await _userManager.FindByIdAsync(id.ToString())
            ?? throw new AppException("User not found.", 404);

        var currentRoles = await _userManager.GetRolesAsync(user);
        var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
        if (!removeResult.Succeeded)
        {
            throw new AppException(string.Join("; ", removeResult.Errors.Select(e => e.Description)));
        }

        var addResult = await _userManager.AddToRolesAsync(user, request.Roles.Distinct());
        if (!addResult.Succeeded)
        {
            throw new AppException(string.Join("; ", addResult.Errors.Select(e => e.Description)));
        }

        user.UpdatedAtUtc = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        var roles = await _userManager.GetRolesAsync(user);
        return Map(user, roles);
    }

    private async Task EnsureDepartmentExistsAsync(Guid? departmentId, CancellationToken cancellationToken)
    {
        if (departmentId is null)
        {
            return;
        }

        var exists = await _dbContext.Departments
            .AnyAsync(x => x.Id == departmentId && x.IsActive, cancellationToken);

        if (!exists)
        {
            throw new AppException("Department not found or inactive.", 400);
        }
    }

    private static void ValidateRoles(IReadOnlyList<string> roles)
    {
        if (roles.Count == 0)
        {
            throw new AppException("At least one role is required.");
        }

        var invalid = roles.Where(r => !RoleNames.All.Contains(r)).ToList();
        if (invalid.Count > 0)
        {
            throw new AppException($"Invalid roles: {string.Join(", ", invalid)}");
        }
    }

    private static UserDto Map(ApplicationUser user, IList<string> roles) =>
        new(
            user.Id,
            user.Email!,
            user.FirstName,
            user.LastName,
            user.DepartmentId,
            user.IsActive,
            user.CreatedAtUtc,
            roles.ToList());
}
