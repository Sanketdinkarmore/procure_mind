using System.Security.Claims;

namespace ProcureMind.Application.Auth;

public interface ITokenService
{
    string CreateAccessToken(Guid userId, string email, IEnumerable<string> roles, IEnumerable<Claim>? extraClaims = null);

    string GenerateRefreshToken();

    string HashToken(string token);
}
