using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Auth;
using ProcureMind.Application.Common;
using ProcureMind.Application.Notifications;
using ProcureMind.Domain.Identity;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Auth;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ProcureMindDbContext _dbContext;
    private readonly ITokenService _tokenService;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<AuthService> _logger;
    private readonly JwtOptions _jwtOptions;
    private readonly FrontendOptions _frontendOptions;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        ProcureMindDbContext dbContext,
        ITokenService tokenService,
        IAuditService auditService,
        INotificationService notificationService,
        ILogger<AuthService> logger,
        IOptions<JwtOptions> jwtOptions,
        IOptions<FrontendOptions> frontendOptions)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _tokenService = tokenService;
        _auditService = auditService;
        _notificationService = notificationService;
        _logger = logger;
        _jwtOptions = jwtOptions.Value;
        _frontendOptions = frontendOptions.Value;
    }

    public async Task<AuthTokensResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email)
            ?? throw new AppException("Invalid email or password.", 401);

        if (!user.IsActive)
        {
            throw new AppException("This account is deactivated.", 403);
        }

        var validPassword = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!validPassword)
        {
            throw new AppException("Invalid email or password.", 401);
        }

        var tokens = await IssueTokensAsync(user, cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            user.Id,
            "Auth.Login",
            nameof(ApplicationUser),
            user.Id), cancellationToken);

        return tokens;
    }

    public async Task<AuthTokensResponse> RefreshAsync(
        RefreshRequest request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = _tokenService.HashToken(request.RefreshToken);
        var existing = await _dbContext.RefreshTokens
            .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken)
            ?? throw new AppException("Invalid refresh token.", 401);

        if (!existing.IsActive)
        {
            throw new AppException("Refresh token is expired or revoked.", 401);
        }

        var user = await _userManager.FindByIdAsync(existing.UserId.ToString())
            ?? throw new AppException("User not found.", 401);

        if (!user.IsActive)
        {
            throw new AppException("This account is deactivated.", 403);
        }

        existing.RevokedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await IssueTokensAsync(user, cancellationToken);
    }

    public async Task LogoutAsync(
        Guid? userId,
        LogoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = _tokenService.HashToken(request.RefreshToken);
        var existing = await _dbContext.RefreshTokens
            .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

        if (existing is null)
        {
            return;
        }

        if (userId is not null && existing.UserId != userId)
        {
            throw new AppException("Refresh token does not belong to the current user.", 403);
        }

        existing.RevokedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            existing.UserId,
            "Auth.Logout",
            nameof(ApplicationUser),
            existing.UserId), cancellationToken);
    }

    public async Task<UserProfileDto> GetMeAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new AppException("User not found.", 404);

        var roles = await _userManager.GetRolesAsync(user);
        return MapProfile(user, roles);
    }

    public async Task ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        // Always succeed to avoid email enumeration.
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive || string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var baseUrl = _frontendOptions.BaseUrl.TrimEnd('/');
        var resetLink = $"{baseUrl}/reset-password"
            + $"?email={Uri.EscapeDataString(user.Email)}"
            + $"&token={Uri.EscapeDataString(token)}";

        try
        {
            await _notificationService.SendPasswordResetAsync(
                user.Email,
                $"{user.FirstName} {user.LastName}".Trim(),
                resetLink,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Delivery problems are recorded on the outbox row; never fail the request
            // or reveal to the caller whether the account exists.
            _logger.LogWarning(
                exception,
                "Could not deliver a password reset message for user {UserId}",
                user.Id);
        }

        await _auditService.RecordAsync(new AuditRecord(
            user.Id,
            "Auth.PasswordResetRequested",
            nameof(ApplicationUser),
            user.Id), cancellationToken);
    }

    public async Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email)
            ?? throw new AppException("Invalid password reset request.", 400);

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new AppException(errors, 400);
        }

        var tokens = await _dbContext.RefreshTokens
            .Where(x => x.UserId == user.Id && x.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.RevokedAtUtc = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            user.Id,
            "Auth.PasswordReset",
            nameof(ApplicationUser),
            user.Id), cancellationToken);
    }

    private async Task<AuthTokensResponse> IssueTokensAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var accessToken = _tokenService.CreateAccessToken(user.Id, user.Email!, roles);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var refreshHash = _tokenService.HashToken(refreshToken);

        _dbContext.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays),
            CreatedAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthTokensResponse(
            accessToken,
            refreshToken,
            DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenMinutes),
            MapProfile(user, roles));
    }

    private static UserProfileDto MapProfile(ApplicationUser user, IList<string> roles) =>
        new(
            user.Id,
            user.Email!,
            user.FirstName,
            user.LastName,
            user.DepartmentId,
            user.IsActive,
            roles.ToList());
}
