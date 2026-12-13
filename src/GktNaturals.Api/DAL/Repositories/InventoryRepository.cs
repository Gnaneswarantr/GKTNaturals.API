using Dapper;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL.Repositories;

public sealed class InventoryRepository(IDbConnectionFactory factory) : IInventoryRepository
{
    private const string StockSelect = """
        SELECT v.Id AS VariantId, v.ProductId, p.Name AS ProductName, c.Name AS CategoryName, v.Sku, v.Size,
               v.StockQuantity, v.ReservedQuantity, v.StockQuantity - v.ReservedQuantity AS AvailableStock,
               v.ReorderLevel, v.IsActive, 0 AS Total
        FROM dbo.ProductVariants v
        INNER JOIN dbo.Products p ON p.Id = v.ProductId
        INNER JOIN dbo.ProductCategories c ON c.Id = p.CategoryId
        """;

    public async Task<PagedRows<StockRow>> ListAsync(
        string? search, bool? lowStock, int page, int pageSize, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var rows = (await conn.QueryAsync<StockRow>(
            """
            SELECT v.Id AS VariantId, v.ProductId, p.Name AS ProductName, c.Name AS CategoryName, v.Sku, v.Size,
                   v.StockQuantity, v.ReservedQuantity, v.StockQuantity - v.ReservedQuantity AS AvailableStock,
                   v.ReorderLevel, v.IsActive, COUNT(*) OVER() AS Total
            FROM dbo.ProductVariants v
            INNER JOIN dbo.Products p ON p.Id = v.ProductId
            INNER JOIN dbo.ProductCategories c ON c.Id = p.CategoryId
            WHERE (@search IS NULL OR p.Name LIKE @pattern OR v.Sku LIKE @pattern OR v.Size LIKE @pattern)
              AND (@lowStock IS NULL OR @lowStock = 0 OR v.StockQuantity - v.ReservedQuantity <= v.ReorderLevel)
            ORDER BY p.Name, v.Volume
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """,
            new { search, pattern = $"%{search}%", lowStock, offset = (page - 1) * pageSize, pageSize })).ToList();

        return new PagedRows<StockRow>(rows, rows.FirstOrDefault()?.Total ?? 0);
    }

    public async Task<InventorySummaryRow> SummaryAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleAsync<InventorySummaryRow>(
            """
            SELECT
                ISNULL(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0) AS TotalSkus,
                ISNULL(SUM(CASE WHEN IsActive = 1 AND StockQuantity - ReservedQuantity <= ReorderLevel
                                AND StockQuantity - ReservedQuantity > 0 THEN 1 ELSE 0 END), 0) AS LowStock,
                ISNULL(SUM(CASE WHEN IsActive = 1 AND StockQuantity - ReservedQuantity <= 0 THEN 1 ELSE 0 END), 0) AS OutOfStock,
                ISNULL(SUM(StockQuantity), 0) AS OnHand,
                ISNULL(SUM(ReservedQuantity), 0) AS Reserved
            FROM dbo.ProductVariants
            """);
    }

    public async Task<StockRow?> GetVariantAsync(int variantId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<StockRow>(StockSelect + " WHERE v.Id = @variantId",
            new { variantId });
    }

    public async Task<bool> TryAdjustStockAsync(int variantId, int delta, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var affected = await conn.ExecuteAsync(
            """
            UPDATE dbo.ProductVariants
            SET StockQuantity = StockQuantity + @delta
            WHERE Id = @variantId AND StockQuantity + @delta >= 0
            """, new { variantId, delta });
        return affected > 0;
    }

    public async Task<int> GetStockAsync(int variantId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT StockQuantity FROM dbo.ProductVariants WHERE Id = @variantId", new { variantId });
    }

    public async Task AddTransactionAsync(StockTransaction transaction, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            INSERT INTO dbo.StockTransactions
                (ProductVariantId, Type, Quantity, BalanceAfter, Reference, Reason, UserId, CreatedAt)
            VALUES (@ProductVariantId, @Type, @Quantity, @BalanceAfter, @Reference, @Reason, @UserId, @CreatedAt)
            """, new
            {
                transaction.ProductVariantId,
                Type = (int)transaction.Type,
                transaction.Quantity,
                transaction.BalanceAfter,
                transaction.Reference,
                transaction.Reason,
                transaction.UserId,
                CreatedAt = transaction.CreatedAt == default ? DateTime.UtcNow : transaction.CreatedAt
            });
    }

    public async Task<IReadOnlyList<StockTransaction>> HistoryAsync(
        int? variantId, int take, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<StockTransaction>(
            """
            SELECT TOP (@take)
                   t.Id, t.ProductVariantId, t.Type, t.Quantity, t.BalanceAfter, t.Reference, t.Reason,
                   t.UserId, t.CreatedAt, v.Sku, p.Name AS ProductName
            FROM dbo.StockTransactions t
            INNER JOIN dbo.ProductVariants v ON v.Id = t.ProductVariantId
            INNER JOIN dbo.Products p ON p.Id = v.ProductId
            WHERE (@variantId IS NULL OR t.ProductVariantId = @variantId)
            ORDER BY t.CreatedAt DESC
            """, new { variantId, take })).ToList();
    }
}
