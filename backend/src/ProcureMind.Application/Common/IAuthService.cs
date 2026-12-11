using ProcureMind.Application.Auth;

namespace ProcureMind.Application.Common;

public interface IAuthService
{
    Task<AuthTokensResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task<AuthTokensResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default);

    Task LogoutAsync(Guid? userId, LogoutRequest request, CancellationToken cancellationToken = default);

    Task<UserProfileDto> GetMeAsync(Guid userId, CancellationToken cancellationToken = default);

    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
}
