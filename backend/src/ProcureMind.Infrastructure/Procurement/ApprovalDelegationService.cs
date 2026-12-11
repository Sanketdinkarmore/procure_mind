using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

public sealed class ApprovalDelegationService : IApprovalDelegationService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUser _currentUser;

    public ApprovalDelegationService(
        ProcureMindDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<DelegationCandidateDto>> GetCandidatesAsync(
        CancellationToken cancellationToken = default)
    {
        var selfId = RequireUserId();

        var self = await _dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == selfId, cancellationToken)
            ?? throw new AppException("The signed-in account was not found.", 404);

        // Only approvals can be delegated, so the pool is the people who already hold one of
        // the approval roles this user holds. A requester has nobody to delegate to; an
        // administrator already approves every step, so any approver can act for them.
        var myRoles = await _userManager.GetRolesAsync(self);
        var isAdmin = myRoles.Contains(RoleNames.Admin, StringComparer.OrdinalIgnoreCase);
        var myApprovalRoles = myRoles
            .Where(role => RoleNames.Approvers.Contains(role, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (myApprovalRoles.Count == 0)
        {
            return [];
        }

        var users = await _dbContext.Users
            .AsNoTracking()
            .Where(user => user.IsActive && user.Id != selfId)
            .OrderBy(user => user.FirstName)
            .ThenBy(user => user.LastName)
            .ToListAsync(cancellationToken);

        var candidates = new List<DelegationCandidateDto>();

        foreach (var user in users)
        {
            var sharedRoles = (await _userManager.GetRolesAsync(user))
                .Where(role => RoleNames.Approvers.Contains(role, StringComparer.OrdinalIgnoreCase))
                .Where(role => isAdmin || myApprovalRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
                .OrderBy(role => role)
                .ToList();

            if (sharedRoles.Count == 0)
            {
                continue;
            }

            candidates.Add(new DelegationCandidateDto(
                user.Id,
                $"{user.FirstName} {user.LastName}".Trim(),
                user.Email ?? string.Empty,
                sharedRoles));
        }

        return candidates;
    }

    public async Task<IReadOnlyList<ApprovalDelegationDto>> GetMineAsync(
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var rows = await _dbContext.ApprovalDelegations
            .AsNoTracking()
            .Where(delegation => delegation.DelegatorUserId == userId
                || delegation.DelegateUserId == userId)
            .OrderByDescending(delegation => delegation.StartsOn)
            .ToListAsync(cancellationToken);

        return await MapAsync(rows, cancellationToken);
    }

    public async Task<IReadOnlyList<ApprovalDelegationDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
        {
            throw new AppException("Only administrators can list every delegation.", 403);
        }

        var rows = await _dbContext.ApprovalDelegations
            .AsNoTracking()
            .OrderByDescending(delegation => delegation.StartsOn)
            .ToListAsync(cancellationToken);

        return await MapAsync(rows, cancellationToken);
    }

    public async Task<ApprovalDelegationDto> CreateAsync(
        CreateDelegationRequest request,
        CancellationToken cancellationToken = default)
    {
        var delegatorId = RequireUserId();

        if (request.DelegateUserId == delegatorId)
        {
            throw new AppException("You cannot delegate approvals to yourself.", 400);
        }

        if (request.EndsOn < request.StartsOn)
        {
            throw new AppException("The delegation must end on or after the day it starts.", 400);
        }

        if (request.EndsOn < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            throw new AppException("The delegation end date is already in the past.", 400);
        }

        var delegateUser = await _dbContext.Users
            .SingleOrDefaultAsync(user => user.Id == request.DelegateUserId, cancellationToken)
            ?? throw new AppException("The selected delegate was not found.", 404);

        if (!delegateUser.IsActive)
        {
            throw new AppException("The selected delegate account is deactivated.", 400);
        }

        var role = string.IsNullOrWhiteSpace(request.Role) ? null : request.Role.Trim();

        if (role is not null)
        {
            if (!RoleNames.All.Contains(role, StringComparer.OrdinalIgnoreCase))
            {
                throw new AppException($"{role} is not a known role.", 400);
            }

            var delegateRoles = await _userManager.GetRolesAsync(delegateUser);
            if (!delegateRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
            {
                throw new AppException(
                    $"The delegate must already hold the {role} role; delegation never grants a new role.",
                    400);
            }
        }

        var entity = new ApplicationDelegationFactory().Create(
            delegatorId, request, role);

        _dbContext.ApprovalDelegations.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return (await MapAsync([entity], cancellationToken))[0];
    }

    public async Task<ApprovalDelegationDto> UpdateAsync(
        Guid id,
        UpdateDelegationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var entity = await _dbContext.ApprovalDelegations
            .SingleOrDefaultAsync(delegation => delegation.Id == id, cancellationToken)
            ?? throw new AppException("Delegation not found.", 404);

        if (entity.DelegatorUserId != userId && !_currentUser.IsInRole(RoleNames.Admin))
        {
            throw new AppException("Only the delegator can change this delegation.", 403);
        }

        if (request.EndsOn < request.StartsOn)
        {
            throw new AppException("The delegation must end on or after the day it starts.", 400);
        }

        entity.StartsOn = request.StartsOn;
        entity.EndsOn = request.EndsOn;
        entity.IsActive = request.IsActive;
        entity.Reason = TrimToNull(request.Reason);
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return (await MapAsync([entity], cancellationToken))[0];
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var entity = await _dbContext.ApprovalDelegations
            .SingleOrDefaultAsync(delegation => delegation.Id == id, cancellationToken)
            ?? throw new AppException("Delegation not found.", 404);

        if (entity.DelegatorUserId != userId && !_currentUser.IsInRole(RoleNames.Admin))
        {
            throw new AppException("Only the delegator can remove this delegation.", 403);
        }

        _dbContext.ApprovalDelegations.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid?> ResolveDelegatorAsync(
        Guid delegateUserId,
        string requiredRole,
        DateOnly onDate,
        CancellationToken cancellationToken = default)
    {
        var delegations = await _dbContext.ApprovalDelegations
            .AsNoTracking()
            .Where(delegation => delegation.DelegateUserId == delegateUserId
                && delegation.IsActive
                && delegation.StartsOn <= onDate
                && delegation.EndsOn >= onDate)
            .ToListAsync(cancellationToken);

        foreach (var delegation in delegations)
        {
            if (delegation.Role is not null
                && !string.Equals(delegation.Role, requiredRole, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var delegator = await _dbContext.Users
                .AsNoTracking()
                .SingleOrDefaultAsync(user => user.Id == delegation.DelegatorUserId, cancellationToken);

            if (delegator is null || !delegator.IsActive)
            {
                continue;
            }

            var delegatorRoles = await _userManager.GetRolesAsync(delegator);
            if (delegatorRoles.Contains(requiredRole, StringComparer.OrdinalIgnoreCase))
            {
                return delegator.Id;
            }
        }

        return null;
    }

    public async Task<IReadOnlyList<Guid>> ResolveDelegateIdsAsync(
        Guid delegatorUserId,
        string requiredRole,
        DateOnly onDate,
        CancellationToken cancellationToken = default) =>
        await _dbContext.ApprovalDelegations
            .AsNoTracking()
            .Where(delegation => delegation.DelegatorUserId == delegatorUserId
                && delegation.IsActive
                && delegation.StartsOn <= onDate
                && delegation.EndsOn >= onDate
                && (delegation.Role == null || delegation.Role == requiredRole))
            .Select(delegation => delegation.DelegateUserId)
            .Distinct()
            .ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<ApprovalDelegationDto>> MapAsync(
        IReadOnlyList<Domain.Procurement.ApprovalDelegation> rows,
        CancellationToken cancellationToken)
    {
        var userIds = rows
            .SelectMany(row => new[] { row.DelegatorUserId, row.DelegateUserId })
            .Distinct()
            .ToList();

        var names = await _dbContext.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new
            {
                user.Id,
                Name = (user.FirstName + " " + user.LastName).Trim()
            })
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        return rows
            .Select(row => new ApprovalDelegationDto(
                row.Id,
                row.DelegatorUserId,
                names.GetValueOrDefault(row.DelegatorUserId, "Unknown user"),
                row.DelegateUserId,
                names.GetValueOrDefault(row.DelegateUserId, "Unknown user"),
                row.Role,
                row.StartsOn,
                row.EndsOn,
                row.IsActive,
                row.IsActive && row.StartsOn <= today && row.EndsOn >= today,
                row.Reason,
                row.CreatedAtUtc))
            .ToList();
    }

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class ApplicationDelegationFactory
    {
        public Domain.Procurement.ApprovalDelegation Create(
            Guid delegatorId,
            CreateDelegationRequest request,
            string? role) =>
            new()
            {
                DelegatorUserId = delegatorId,
                DelegateUserId = request.DelegateUserId,
                Role = role,
                StartsOn = request.StartsOn,
                EndsOn = request.EndsOn,
                IsActive = true,
                Reason = TrimToNull(request.Reason),
                CreatedByUserId = delegatorId
            };
    }
}
