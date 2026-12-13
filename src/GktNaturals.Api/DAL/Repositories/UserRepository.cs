using Dapper;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL.Repositories;

public sealed class UserRepository(IDbConnectionFactory factory) : IUserRepository
{
    private const string UserSelect = """
        SELECT u.Id, u.FullName, u.Mobile, u.Email, u.PasswordHash, u.RoleId, u.IsActive, u.CreatedAt,
               u.LastLoginAt, u.RefreshTokenHash, u.RefreshTokenExpiresAt, u.InternalNotes,
               r.Name AS RoleName
        FROM dbo.Users u
        INNER JOIN dbo.Roles r ON r.Id = u.RoleId
        """;

    private sealed record CountsRow(int Total, int Active, int Delivered);

    public async Task<bool> MobileExistsAsync(string mobile, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Users WHERE Mobile = @mobile", new { mobile }) > 0;
    }

    public async Task<bool> EmailExistsAsync(string email, int? excludeUserId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Users WHERE Email = @email AND (@excludeUserId IS NULL OR Id <> @excludeUserId)",
            new { email, excludeUserId }) > 0;
    }

    public async Task<User?> GetByMobileOrEmailAsync(string mobile, string email, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<User>(UserSelect + " WHERE u.Mobile = @mobile OR u.Email = @email",
            new { mobile, email })).FirstOrDefault();
    }

    public async Task<User?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<User>(UserSelect + " WHERE u.Id = @id", new { id });
    }

    public async Task<User?> GetByRefreshTokenHashAsync(string hash, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<User>(UserSelect + " WHERE u.RefreshTokenHash = @hash", new { hash });
    }

    public async Task<Role?> GetRoleByNameAsync(string name, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<Role>(
            "SELECT Id, Name, Description, IsSystem FROM dbo.Roles WHERE Name = @name", new { name });
    }

    public async Task<Role?> GetRoleByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<Role>(
            "SELECT Id, Name, Description, IsSystem FROM dbo.Roles WHERE Id = @id", new { id });
    }

    public async Task<string[]> GetPermissionsAsync(int roleId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<string>(
            "SELECT PermissionKey FROM dbo.RolePermissions WHERE RoleId = @roleId ORDER BY PermissionKey",
            new { roleId })).ToArray();
    }

    public async Task<int> CreateUserAsync(User user, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Users (FullName, Mobile, Email, PasswordHash, RoleId, IsActive, CreatedAt, InternalNotes)
            VALUES (@FullName, @Mobile, @Email, @PasswordHash, @RoleId, @IsActive, @CreatedAt, @InternalNotes);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, user);
    }

    public async Task UpdateUserAsync(User user, bool updatePassword, bool clearRefreshToken, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var sql = """
            UPDATE dbo.Users
            SET FullName = @FullName, Mobile = @Mobile, Email = @Email, RoleId = @RoleId,
                IsActive = @IsActive, InternalNotes = @InternalNotes
            """ + (updatePassword ? ", PasswordHash = @PasswordHash" : string.Empty)
                + (clearRefreshToken ? ", RefreshTokenHash = NULL, RefreshTokenExpiresAt = NULL" : string.Empty)
                + " WHERE Id = @Id";

        await conn.ExecuteAsync(sql, user);
    }

    public async Task MarkLoginAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Users SET LastLoginAt = @now WHERE Id = @userId",
            new { now = DateTime.UtcNow, userId });
    }

    public async Task SaveRefreshTokenAsync(int userId, string hash, DateTime expiresAt, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            "UPDATE dbo.Users SET RefreshTokenHash = @hash, RefreshTokenExpiresAt = @expiresAt WHERE Id = @userId",
            new { hash, expiresAt, userId });
    }

    public async Task ClearRefreshTokenAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            "UPDATE dbo.Users SET RefreshTokenHash = NULL, RefreshTokenExpiresAt = NULL WHERE Id = @userId",
            new { userId });
    }

    public async Task UpdateProfileAsync(int userId, string fullName, string? email, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Users SET FullName = @fullName, Email = @email WHERE Id = @userId",
            new { fullName, email, userId });
    }

    public async Task UpdatePasswordAsync(int userId, string passwordHash, bool clearRefreshToken, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var sql = "UPDATE dbo.Users SET PasswordHash = @passwordHash"
                  + (clearRefreshToken ? ", RefreshTokenHash = NULL, RefreshTokenExpiresAt = NULL" : string.Empty)
                  + " WHERE Id = @userId";
        await conn.ExecuteAsync(sql, new { passwordHash, userId });
    }

    public async Task<IReadOnlyList<CustomerAddress>> GetAddressesAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<CustomerAddress>(
            "SELECT * FROM dbo.CustomerAddresses WHERE UserId = @userId ORDER BY IsDefault DESC, Id DESC",
            new { userId })).ToList();
    }

    public async Task<CustomerAddress?> GetAddressAsync(int id, int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<CustomerAddress>(
            "SELECT * FROM dbo.CustomerAddresses WHERE Id = @id AND UserId = @userId", new { id, userId });
    }

    public async Task<CustomerAddress?> GetDefaultAddressAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<CustomerAddress>(
            """
            SELECT TOP 1 * FROM dbo.CustomerAddresses
            WHERE UserId = @userId
            ORDER BY IsDefault DESC, Id DESC
            """, new { userId });
    }

    public async Task<bool> HasAddressesAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.CustomerAddresses WHERE UserId = @userId", new { userId }) > 0;
    }

    public async Task<int> CreateAddressAsync(CustomerAddress address, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.CustomerAddresses
                (UserId, RecipientName, Phone, Line1, Line2, Landmark, City, State, Pincode, IsDefault, CreatedAt)
            VALUES (@UserId, @RecipientName, @Phone, @Line1, @Line2, @Landmark, @City, @State, @Pincode, @IsDefault, @CreatedAt);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, address);
    }

    public async Task UpdateAddressAsync(CustomerAddress address, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            UPDATE dbo.CustomerAddresses
            SET RecipientName = @RecipientName, Phone = @Phone, Line1 = @Line1, Line2 = @Line2,
                Landmark = @Landmark, City = @City, State = @State, Pincode = @Pincode, IsDefault = @IsDefault
            WHERE Id = @Id AND UserId = @UserId
            """, address);
    }

    public async Task DeleteAddressAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("DELETE FROM dbo.CustomerAddresses WHERE Id = @id", new { id });
    }

    public async Task ClearDefaultAddressAsync(int userId, int? exceptId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            "UPDATE dbo.CustomerAddresses SET IsDefault = 0 WHERE UserId = @userId AND (@exceptId IS NULL OR Id <> @exceptId)",
            new { userId, exceptId });
    }

    public async Task SetDefaultAddressAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.CustomerAddresses SET IsDefault = 1 WHERE Id = @id", new { id });
    }

    public async Task<IReadOnlyList<WishlistItem>> GetWishlistAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<WishlistItem>(
            "SELECT * FROM dbo.WishlistItems WHERE UserId = @userId ORDER BY CreatedAt DESC",
            new { userId })).ToList();
    }

    public async Task<bool> WishlistExistsAsync(int userId, int productId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.WishlistItems WHERE UserId = @userId AND ProductId = @productId",
            new { userId, productId }) > 0;
    }

    public async Task AddWishlistAsync(int userId, int productId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            IF NOT EXISTS (SELECT 1 FROM dbo.WishlistItems WHERE UserId = @userId AND ProductId = @productId)
                INSERT INTO dbo.WishlistItems (UserId, ProductId, CreatedAt) VALUES (@userId, @productId, @now)
            """, new { userId, productId, now = DateTime.UtcNow });
    }

    public async Task RemoveWishlistAsync(int userId, int productId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("DELETE FROM dbo.WishlistItems WHERE UserId = @userId AND ProductId = @productId",
            new { userId, productId });
    }

    public async Task<int> CountWishlistAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.WishlistItems WHERE UserId = @userId", new { userId });
    }

    public async Task<(int Total, int Active, int Delivered)> GetOrderCountsAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var row = await conn.QuerySingleAsync<CountsRow>(
            """
            SELECT COUNT(*) AS Total,
                   ISNULL(SUM(CASE WHEN Status NOT IN (6,7,8) THEN 1 ELSE 0 END), 0) AS Active,
                   ISNULL(SUM(CASE WHEN Status = 6 THEN 1 ELSE 0 END), 0) AS Delivered
            FROM dbo.SalesOrders WHERE UserId = @userId
            """, new { userId });
        return (row.Total, row.Active, row.Delivered);
    }

    public async Task<PagedRows<CustomerListRow>> ListCustomersAsync(
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var rows = (await conn.QueryAsync<CustomerListRow>(
            """
            SELECT u.Id, u.FullName, u.Mobile, u.Email, u.CreatedAt, u.IsActive,
                   (SELECT COUNT(*) FROM dbo.SalesOrders o WHERE o.UserId = u.Id) AS OrderCount,
                   (SELECT ISNULL(SUM(o.GrandTotal), 0) FROM dbo.SalesOrders o
                     WHERE o.UserId = u.Id AND o.Status NOT IN (7,8)) AS TotalSpent,
                   COUNT(*) OVER() AS Total
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.Id = u.RoleId
            WHERE r.Name = 'Customer'
              AND (@search IS NULL OR u.FullName LIKE @pattern OR u.Mobile LIKE @pattern OR u.Email LIKE @pattern)
            ORDER BY u.CreatedAt DESC
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """,
            new { search, pattern = $"%{search}%", offset = (page - 1) * pageSize, pageSize })).ToList();

        return new PagedRows<CustomerListRow>(rows, rows.FirstOrDefault()?.Total ?? 0);
    }

    public async Task<CustomerDetailRow?> GetCustomerAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<CustomerDetailRow>(
            """
            SELECT u.Id, u.FullName, u.Mobile, u.Email, u.CreatedAt, u.IsActive, r.Name AS Role,
                   u.InternalNotes,
                   (SELECT COUNT(*) FROM dbo.SalesOrders o WHERE o.UserId = u.Id) AS TotalOrders,
                   (SELECT ISNULL(SUM(o.GrandTotal), 0) FROM dbo.SalesOrders o
                     WHERE o.UserId = u.Id AND o.Status NOT IN (7,8)) AS TotalSpent
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.Id = u.RoleId
            WHERE u.Id = @id AND r.Name = 'Customer'
            """, new { id });
    }

    public async Task UpdateCustomerStatusAsync(int id, bool isActive, string? notes, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            UPDATE dbo.Users
            SET IsActive = @isActive, InternalNotes = @notes,
                RefreshTokenHash = CASE WHEN @isActive = 1 THEN RefreshTokenHash ELSE NULL END
            WHERE Id = @id
            """, new { id, isActive, notes });
    }

    public async Task<IReadOnlyList<AdminUserRow>> ListStaffAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<AdminUserRow>(
            """
            SELECT u.Id, u.FullName, u.Mobile, u.Email, r.Name AS Role, u.RoleId, u.IsActive, u.CreatedAt, u.LastLoginAt
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.Id = u.RoleId
            ORDER BY u.RoleId, u.FullName
            """)).ToList();
    }

    public async Task<bool> RoleExistsAsync(int roleId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Roles WHERE Id = @roleId", new { roleId }) > 0;
    }

    public async Task<IReadOnlyList<RoleRow>> ListRolesAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<RoleRow>(
            """
            SELECT r.Id, r.Name, r.Description, r.IsSystem,
                   (SELECT STRING_AGG(rp.PermissionKey, ',') FROM dbo.RolePermissions rp WHERE rp.RoleId = r.Id) AS Permissions,
                   (SELECT COUNT(*) FROM dbo.Users u WHERE u.RoleId = r.Id) AS UserCount
            FROM dbo.Roles r
            ORDER BY r.Id
            """)).ToList();
    }

    public async Task<int> CreateRoleAsync(
        string name, string? description, IReadOnlyList<string> permissions, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var roleId = await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Roles (Name, Description, IsSystem) VALUES (@name, @description, 0);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, new { name, description }, tx);

        foreach (var permission in permissions.Distinct())
        {
            await conn.ExecuteAsync(
                "INSERT INTO dbo.RolePermissions (RoleId, PermissionKey) VALUES (@roleId, @permission)",
                new { roleId, permission }, tx);
        }

        tx.Commit();
        return roleId;
    }

    public async Task UpdateRoleAsync(
        int id, string name, string? description, IReadOnlyList<string> permissions, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        await conn.ExecuteAsync("UPDATE dbo.Roles SET Name = @name, Description = @description WHERE Id = @id",
            new { id, name, description }, tx);
        await conn.ExecuteAsync("DELETE FROM dbo.RolePermissions WHERE RoleId = @id", new { id }, tx);

        foreach (var permission in permissions.Distinct())
        {
            await conn.ExecuteAsync(
                "INSERT INTO dbo.RolePermissions (RoleId, PermissionKey) VALUES (@id, @permission)",
                new { id, permission }, tx);
        }

        tx.Commit();
    }

    public async Task<IReadOnlyList<PermissionRow>> ListPermissionsAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<PermissionRow>(
            "SELECT [Key], Module, Description FROM dbo.Permissions ORDER BY Module, [Key]")).ToList();
    }

    public async Task<IReadOnlyList<string>> ListPermissionKeysAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<string>("SELECT [Key] FROM dbo.Permissions")).ToList();
    }
}
