namespace ProcureMind.Application.Auth;

public record UserProfileViewDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    Guid? DepartmentId,
    string? DepartmentName,
    IReadOnlyList<string> Roles,
    bool NotifyApprovalEmails,
    bool NotifyOverdueEmails,
    bool NotifyDailyDigest);

public record UpdateProfileRequest(
    string FirstName,
    string LastName,
    bool NotifyApprovalEmails,
    bool NotifyOverdueEmails,
    bool NotifyDailyDigest);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public interface IProfileService
{
    Task<UserProfileViewDto> GetAsync(CancellationToken cancellationToken = default);

    Task<UserProfileViewDto> UpdateAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);
}
