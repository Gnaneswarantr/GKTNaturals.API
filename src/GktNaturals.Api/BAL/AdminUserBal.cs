using System.Text.RegularExpressions;
using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.Domain;
using GktNaturals.Api.Infrastructure;

namespace GktNaturals.Api.BAL;

public class AdminUserBal(IUserRepository users, ISettingsRepository settings)
{
    public async Task<AdminUserDto[]> UsersAsync(CancellationToken ct = default)
    {
        var rows = await users.ListStaffAsync(ct);
        return rows.Select(r => new AdminUserDto(
            r.Id, r.FullName, r.Mobile, r.Email, r.Role, r.RoleId, r.IsActive, r.CreatedAt, r.LastLoginAt)).ToArray();
    }

    public async Task<int> CreateUserAsync(AdminUserRequest request, int actorId, CancellationToken ct = default)
    {
        var error = await ValidateUserAsync(request, null, ct);
        if (error is not null) throw new DomainException(error);

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Mobile = request.Mobile.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant(),
            PasswordHash = PasswordHasher.Hash(request.Password!),
            RoleId = request.RoleId,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        user.Id = await users.CreateUserAsync(user, ct);

        await settings.AddAuditAsync(new AuditLog
        {
            UserId = actorId,
            Action = "staff.create",
            Entity = "User",
            EntityId = user.Id.ToString(),
            Details = $"{user.FullName} ({user.Mobile})",
            CreatedAt = DateTime.UtcNow
        }, ct);

        return user.Id;
    }

    public async Task UpdateUserAsync(int id, AdminUserRequest request, int actorId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(id, ct)
                   ?? throw new DomainException("Staff member not found.", 404);

        var error = await ValidateUserAsync(request, id, ct);
        if (error is not null) throw new DomainException(error);

        if (id == actorId && !request.IsActive)
            throw new DomainException("You cannot deactivate your own account.");

        var updatePassword = !string.IsNullOrWhiteSpace(request.Password);
        if (updatePassword && request.Password!.Length < 8)
            throw new DomainException("Password must be at least 8 characters.");

        user.FullName = request.FullName.Trim();
        user.Mobile = request.Mobile.Trim();
        user.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        user.RoleId = request.RoleId;
        user.IsActive = request.IsActive;
        if (updatePassword) user.PasswordHash = PasswordHasher.Hash(request.Password!);

        await users.UpdateUserAsync(user, updatePassword, updatePassword, ct);

        await settings.AddAuditAsync(new AuditLog
        {
            UserId = actorId,
            Action = "staff.update",
            Entity = "User",
            EntityId = id.ToString(),
            Details = $"{user.FullName}, active={user.IsActive}, role={user.RoleId}",
            CreatedAt = DateTime.UtcNow
        }, ct);
    }

    public async Task DeactivateUserAsync(int id, int actorId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(id, ct)
                   ?? throw new DomainException("Staff member not found.", 404);

        if (id == actorId) throw new DomainException("You cannot deactivate your own account.");

        user.IsActive = false;
        await users.UpdateUserAsync(user, false, true, ct);

        await settings.AddAuditAsync(new AuditLog
        {
            UserId = actorId,
            Action = "staff.deactivate",
            Entity = "User",
            EntityId = id.ToString(),
            CreatedAt = DateTime.UtcNow
        }, ct);
    }

    public async Task<RoleDto[]> RolesAsync(CancellationToken ct = default)
    {
        var rows = await users.ListRolesAsync(ct);
        return rows.Select(r => new RoleDto(
            r.Id,
            r.Name,
            r.Description,
            r.IsSystem,
            string.IsNullOrWhiteSpace(r.Permissions) ? [] : r.Permissions.Split(',', StringSplitOptions.RemoveEmptyEntries),
            r.UserCount)).ToArray();
    }

    public async Task<int> CreateRoleAsync(RoleRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new DomainException("Role name is required.");

        var existing = await users.ListRolesAsync(ct);
        if (existing.Any(r => string.Equals(r.Name, request.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("A role with this name already exists.", 409);

        var valid = await users.ListPermissionKeysAsync(ct);
        var permissions = request.Permissions.Where(valid.Contains).Distinct().ToList();

        return await users.CreateRoleAsync(request.Name.Trim(), request.Description?.Trim(), permissions, ct);
    }

    public async Task UpdateRoleAsync(int id, RoleRequest request, int actorId, CancellationToken ct = default)
    {
        var roles = await users.ListRolesAsync(ct);
        _ = roles.FirstOrDefault(r => r.Id == id) ?? throw new DomainException("Role not found.", 404);

        if (string.IsNullOrWhiteSpace(request.Name)) throw new DomainException("Role name is required.");

        if (roles.Any(r => r.Id != id && string.Equals(r.Name, request.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("A role with this name already exists.", 409);

        var valid = await users.ListPermissionKeysAsync(ct);
        var permissions = request.Permissions.Where(valid.Contains).Distinct().ToList();

        await users.UpdateRoleAsync(id, request.Name.Trim(), request.Description?.Trim(), permissions, ct);

        await settings.AddAuditAsync(new AuditLog
        {
            UserId = actorId,
            Action = "role.update",
            Entity = "Role",
            EntityId = id.ToString(),
            Details = $"{request.Name.Trim()}: {string.Join(", ", permissions)}",
            CreatedAt = DateTime.UtcNow
        }, ct);
    }

    public async Task<PermissionDto[]> PermissionsAsync(CancellationToken ct = default)
    {
        var rows = await users.ListPermissionsAsync(ct);
        return rows.Select(r => new PermissionDto(r.Key, r.Module, r.Description)).ToArray();
    }

    private async Task<string?> ValidateUserAsync(AdminUserRequest request, int? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FullName)) return "Full name is required.";
        if (!Regex.IsMatch(request.Mobile ?? string.Empty, @"^[6-9]\d{9}$")) return "Enter a valid 10-digit mobile number.";
        if (!string.IsNullOrWhiteSpace(request.Email) &&
            !Regex.IsMatch(request.Email, @"^[^@\s]+@[^@\s]+\.[a-zA-Z]{2,}$")) return "Enter a valid email address.";

        if (userId is null && (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8))
            return "Password must be at least 8 characters.";

        if (!await users.RoleExistsAsync(request.RoleId, ct)) return "Choose a valid role.";

        if (await users.MobileExistsAsync(request.Mobile!.Trim(), ct) && userId is null)
            return "Another account already uses this mobile number.";

        var email = request.Email?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(email) && await users.EmailExistsAsync(email, userId, ct))
            return "Another account already uses this email address.";

        return null;
    }
}
