using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace GktNaturals.Api.Infrastructure;

public class JwtOptions
{
    public string Issuer { get; set; } = "GktNaturals";
    public string Audience { get; set; } = "GktNaturals.Web";
    public string Key { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 120;
    public int RefreshTokenDays { get; set; } = 7;

    public SymmetricSecurityKey SigningKey() => new(Encoding.UTF8.GetBytes(Key));
}

public class TokenService(JwtOptions options)
{
    public (string Token, DateTime ExpiresAt) CreateAccessToken(int userId, string name, string? email, string role, IEnumerable<string> permissions)
    {
        var expires = DateTime.UtcNow.AddMinutes(options.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, name),
            new(ClaimTypes.Role, role),
            new("role", role),
            new("email", email ?? string.Empty)
        };
        claims.AddRange(permissions.Distinct().Select(p => new Claim("perm", p)));

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddSeconds(-5),
            expires: expires,
            signingCredentials: new SigningCredentials(options.SigningKey(), SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public string CreateRefreshToken() => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
}

public static class ClaimsPrincipalExtensions
{
    public static int? UserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : null;
    }

    public static int RequireUserId(this ClaimsPrincipal principal) =>
        principal.UserId() ?? throw new UnauthorizedAccessException("Authenticated user required.");

    public static string RoleName(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.Role) ?? "Customer";

    public static string[] Permissions(this ClaimsPrincipal principal) =>
        principal.FindAll("perm").Select(c => c.Value).ToArray();

    public static bool HasPermission(this ClaimsPrincipal principal, string permission) =>
        principal.IsInRole("Admin") || principal.FindAll("perm").Any(c => c.Value == permission);
}
