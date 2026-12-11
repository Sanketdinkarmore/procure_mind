namespace ProcureMind.Application.Auth;

public record LoginRequest(string Email, string Password);

public record RefreshRequest(string RefreshToken);

public record LogoutRequest(string RefreshToken);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string Email, string Token, string NewPassword);

public record AuthTokensResponse(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    UserProfileDto User);

public record UserProfileDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    Guid? DepartmentId,
    bool IsActive,
    IReadOnlyList<string> Roles);
