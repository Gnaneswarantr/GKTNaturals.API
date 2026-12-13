using Dapper;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL.Repositories;

public sealed class CartRepository(IDbConnectionFactory factory) : ICartRepository
{
    private const string CartSelect = """
        SELECT Id, CartKey, CouponCode, UserId, CreatedAt, UpdatedAt FROM dbo.Carts
        """;

    private const string LineSelect = """
        SELECT ci.Id, ci.CartId, ci.ProductVariantId AS VariantId, ci.ComboId, ci.Quantity,
               p.Name AS ProductName, v.Size, v.Sku,
               (SELECT TOP 1 i.Url FROM dbo.ProductImages i
                 WHERE i.ProductId = p.Id ORDER BY i.IsPrimary DESC, i.DisplayOrder) AS ImageUrl,
               CASE WHEN v.Id IS NULL THEN NULL ELSE CASE WHEN v.SalePrice > 0 THEN v.SalePrice ELSE v.Mrp END END AS UnitPrice,
               ISNULL(v.IsActive, 0) AS VariantActive,
               ISNULL(p.IsActive, 0) AS ProductActive,
               CASE WHEN v.Id IS NULL THEN 0 ELSE v.StockQuantity - v.ReservedQuantity END AS AvailableStock,
               c.Name AS ComboName, c.ComboPrice, ISNULL(c.IsActive, 0) AS ComboActive
        FROM dbo.CartItems ci
        LEFT JOIN dbo.ProductVariants v ON v.Id = ci.ProductVariantId
        LEFT JOIN dbo.Products p ON p.Id = v.ProductId
        LEFT JOIN dbo.Combos c ON c.Id = ci.ComboId
        """;

    public async Task<Cart?> GetByUserIdAsync(int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QueryFirstOrDefaultAsync<Cart>(
            CartSelect + " WHERE UserId = @userId ORDER BY Id DESC", new { userId });
    }

    public async Task<Cart?> GetByKeyAsync(string cartKey, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<Cart>(CartSelect + " WHERE CartKey = @cartKey", new { cartKey });
    }

    public async Task<Cart?> GetByIdAsync(int cartId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<Cart>(CartSelect + " WHERE Id = @cartId", new { cartId });
    }

    public async Task<Cart> CreateAsync(string cartKey, int? userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var now = DateTime.UtcNow;
        var id = await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Carts (CartKey, UserId, CreatedAt, UpdatedAt)
            VALUES (@cartKey, @userId, @now, @now);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, new { cartKey, userId, now });

        return new Cart { Id = id, CartKey = cartKey, UserId = userId, CreatedAt = now, UpdatedAt = now };
    }

    public async Task ClaimAsync(int cartId, int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Carts SET UserId = @userId, UpdatedAt = @now WHERE Id = @cartId",
            new { cartId, userId, now = DateTime.UtcNow });
    }

    public async Task<IReadOnlyList<CartLineRow>> GetLinesAsync(int cartId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<CartLineRow>(LineSelect + " WHERE ci.CartId = @cartId ORDER BY ci.Id",
            new { cartId })).ToList();
    }

    public async Task<int> AddItemAsync(int cartId, int? variantId, int? comboId, int quantity, CancellationToken ct = default)
    {
        using var conn = factory.Create();

        var existingId = variantId.HasValue
            ? await conn.ExecuteScalarAsync<int?>(
                "SELECT TOP 1 Id FROM dbo.CartItems WHERE CartId = @cartId AND ProductVariantId = @variantId",
                new { cartId, variantId })
            : await conn.ExecuteScalarAsync<int?>(
                "SELECT TOP 1 Id FROM dbo.CartItems WHERE CartId = @cartId AND ComboId = @comboId",
                new { cartId, comboId });

        if (existingId.HasValue)
        {
            await conn.ExecuteAsync("UPDATE dbo.CartItems SET Quantity = Quantity + @quantity WHERE Id = @id",
                new { quantity, id = existingId.Value });
            return existingId.Value;
        }

        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.CartItems (CartId, ProductVariantId, ComboId, Quantity)
            VALUES (@cartId, @variantId, @comboId, @quantity);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, new { cartId, variantId, comboId, quantity });
    }

    public async Task UpdateQuantityAsync(int itemId, int quantity, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.CartItems SET Quantity = @quantity WHERE Id = @itemId",
            new { itemId, quantity });
    }

    public async Task DeleteItemAsync(int itemId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("DELETE FROM dbo.CartItems WHERE Id = @itemId", new { itemId });
    }

    public async Task ClearItemsAsync(int cartId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("DELETE FROM dbo.CartItems WHERE CartId = @cartId", new { cartId });
    }

    public async Task SetCouponAsync(int cartId, string? code, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Carts SET CouponCode = @code, UpdatedAt = @now WHERE Id = @cartId",
            new { cartId, code, now = DateTime.UtcNow });
    }

    public async Task TouchAsync(int cartId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Carts SET UpdatedAt = @now WHERE Id = @cartId",
            new { cartId, now = DateTime.UtcNow });
    }

    public async Task DeleteAsync(int cartId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("DELETE FROM dbo.Carts WHERE Id = @cartId", new { cartId });
    }
}
