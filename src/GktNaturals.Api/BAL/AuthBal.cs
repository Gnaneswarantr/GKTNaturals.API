using System.Text.RegularExpressions;
using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.Domain;
using GktNaturals.Api.Infrastructure;

namespace GktNaturals.Api.BAL;

public class AuthBal(IUserRepository users, TokenService tokens, JwtOptions jwt, CartBal carts)
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var name = request.FullName?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length < 2)
            throw new DomainException("Enter your full name.");

        if (!Regex.IsMatch(request.Mobile ?? string.Empty, @"^[6-9]\d{9}$"))
            throw new DomainException("Enter a valid 10-digit Indian mobile number.");

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            throw new DomainException("Password must be at least 8 characters.");

        if (!string.IsNullOrWhiteSpace(request.Email) && !Regex.IsMatch(request.Email, @"^[^@\s]+@[^@\s]+\.[a-zA-Z]{2,}$"))
            throw new DomainException("Enter a valid email address.");

        if (await users.MobileExistsAsync(request.Mobile!, ct))
            throw new DomainException("An account already exists with this mobile number.", 409);

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        if (email is not null && await users.EmailExistsAsync(email, null, ct))
            throw new DomainException("An account already exists with this email address.", 409);

        var role = await users.GetRoleByNameAsync("Customer", ct)
                   ?? throw new DomainException("Customer role is not configured.", 500);

        var user = new User
        {
            FullName = name,
            Mobile = request.Mobile!.Trim(),
            Email = email,
            PasswordHash = PasswordHasher.Hash(request.Password),
            RoleId = role.Id,
            RoleName = role.Name
        };

        user.Id = await users.CreateUserAsync(user, ct);

        if (!string.IsNullOrWhiteSpace(request.CartKey))
        {
            await carts.MergeAsync(user.Id, request.CartKey, ct);
        }

        return await BuildResponseAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var identifier = request.MobileOrEmail?.Trim();
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(request.Password))
            throw new DomainException("Enter your mobile or email and password.");

        var user = await users.GetByMobileOrEmailAsync(identifier, identifier.ToLowerInvariant(), ct);

        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            throw new DomainException("Incorrect mobile/email or password.", 401);

        if (!user.IsActive)
            throw new DomainException("This account has been deactivated. Please contact support.", 403);

        await users.MarkLoginAsync(user.Id, ct);

        if (!string.IsNullOrWhiteSpace(request.CartKey))
        {
            await carts.MergeAsync(user.Id, request.CartKey, ct);
        }

        return await BuildResponseAsync(user, ct);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            throw new DomainException("Refresh token missing.", 401);

        var hash = PasswordHasher.Sha256(request.RefreshToken);
        var user = await users.GetByRefreshTokenHashAsync(hash, ct);

        if (user is null || user.RefreshTokenExpiresAt is null || user.RefreshTokenExpiresAt < DateTime.UtcNow || !user.IsActive)
            throw new DomainException("Session expired. Please sign in again.", 401);

        return await BuildResponseAsync(user, ct);
    }

    public async Task LogoutAsync(int userId, CancellationToken ct = default)
    {
        await users.ClearRefreshTokenAsync(userId, ct);
    }

    public async Task<UserProfileDto> MeAsync(int userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct)
                   ?? throw new DomainException("Account not found.", 404);
        var permissions = await users.GetPermissionsAsync(user.RoleId, ct);
        return new UserProfileDto(user.Id, user.FullName, user.Mobile, user.Email, user.RoleName, permissions);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(int userId, ProfileUpdateRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct)
                   ?? throw new DomainException("Account not found.", 404);

        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length < 2)
            throw new DomainException("Enter your full name.");

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        if (email is not null && await users.EmailExistsAsync(email, userId, ct))
            throw new DomainException("That email address is already in use.", 409);

        await users.UpdateProfileAsync(userId, request.FullName.Trim(), email, ct);

        var permissions = await users.GetPermissionsAsync(user.RoleId, ct);
        return new UserProfileDto(user.Id, request.FullName.Trim(), user.Mobile, email, user.RoleName, permissions);
    }

    public async Task ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct)
                   ?? throw new DomainException("Account not found.", 404);

        if (!PasswordHasher.Verify(request.CurrentPassword ?? string.Empty, user.PasswordHash))
            throw new DomainException("Current password is incorrect.");

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            throw new DomainException("New password must be at least 8 characters.");

        await users.UpdatePasswordAsync(userId, PasswordHasher.Hash(request.NewPassword), true, ct);
    }

    private async Task<AuthResponse> BuildResponseAsync(User user, CancellationToken ct)
    {
        var roleName = string.IsNullOrWhiteSpace(user.RoleName)
            ? (await users.GetRoleByIdAsync(user.RoleId, ct))?.Name ?? "Customer"
            : user.RoleName;

        var permissions = await users.GetPermissionsAsync(user.RoleId, ct);
        var (accessToken, expiresAt) = tokens.CreateAccessToken(user.Id, user.FullName, user.Email, roleName, permissions);
        var refreshToken = tokens.CreateRefreshToken();

        await users.SaveRefreshTokenAsync(user.Id, PasswordHasher.Sha256(refreshToken),
            DateTime.UtcNow.AddDays(jwt.RefreshTokenDays), ct);

        return new AuthResponse(
            accessToken,
            refreshToken,
            expiresAt,
            new UserProfileDto(user.Id, user.FullName, user.Mobile, user.Email, roleName, permissions));
    }
}
