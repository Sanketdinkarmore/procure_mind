namespace ProcureMind.Application.Procurement;

public record ApprovalDelegationDto(
    Guid Id,
    Guid DelegatorUserId,
    string DelegatorName,
    Guid DelegateUserId,
    string DelegateName,
    string? Role,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool IsActive,
    bool IsCurrentlyEffective,
    string? Reason,
    DateTime CreatedAtUtc);

public record CreateDelegationRequest(
    Guid DelegateUserId,
    string? Role,
    DateOnly StartsOn,
    DateOnly EndsOn,
    string? Reason);

public record UpdateDelegationRequest(
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool IsActive,
    string? Reason);

/// <summary>A possible delegate: an active user with the roles they already hold.</summary>
public record DelegationCandidateDto(
    Guid Id,
    string Name,
    string Email,
    IReadOnlyList<string> Roles);

public interface IApprovalDelegationService
{
    Task<IReadOnlyList<DelegationCandidateDto>> GetCandidatesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Delegations this user gave or received.</summary>
    Task<IReadOnlyList<ApprovalDelegationDto>> GetMineAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalDelegationDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<ApprovalDelegationDto> CreateAsync(
        CreateDelegationRequest request,
        CancellationToken cancellationToken = default);

    Task<ApprovalDelegationDto> UpdateAsync(
        Guid id,
        UpdateDelegationRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The user whose authority this delegate may borrow for the step, or null.
    /// Only an active delegation covering today, where the delegate already holds the
    /// required role, is honoured.
    /// </summary>
    Task<Guid?> ResolveDelegatorAsync(
        Guid delegateUserId,
        string requiredRole,
        DateOnly onDate,
        CancellationToken cancellationToken = default);

    /// <summary>User ids currently acting for the delegator on that role.</summary>
    Task<IReadOnlyList<Guid>> ResolveDelegateIdsAsync(
        Guid delegatorUserId,
        string requiredRole,
        DateOnly onDate,
        CancellationToken cancellationToken = default);
}
