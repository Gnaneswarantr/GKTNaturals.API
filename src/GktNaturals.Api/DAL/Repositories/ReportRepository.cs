using Dapper;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL.Repositories;

public sealed class ReportRepository(IDbConnectionFactory factory) : IReportRepository
{
    private sealed record TotalsRow(decimal Sales, int OrderCount, int PendingCount);
    private sealed record TrendRow(DateTime D, decimal Total);
    private sealed record StatusRow(int Status, int Count);
    private sealed record ReportTotalsRow(decimal GrossSales, int OrderCount, decimal Refunded, int RefundCount);
    private sealed record TopRow(string ProductName, string VariantSize, int Quantity, decimal Revenue);
    private sealed record PaymentRow(int Method, int Count, decimal Amount);
    private sealed record MovementRow(DateTime CreatedAt, string Sku, string ProductName, int Type, int Quantity, int BalanceAfter, string? Reference);

    public async Task<DashboardData> GetDashboardAsync(DateTime start, DateTime end, CancellationToken ct = default)
    {
        using var conn = factory.Create();

        var totals = await conn.QuerySingleAsync<TotalsRow>(
            """
            SELECT ISNULL(SUM(CASE WHEN Status NOT IN (7,8) THEN GrandTotal END), 0) AS Sales,
                   COUNT(*) AS OrderCount,
                   ISNULL(SUM(CASE WHEN Status IN (1,2,3) THEN 1 ELSE 0 END), 0) AS PendingCount
            FROM dbo.SalesOrders
            WHERE PlacedAt >= @start AND PlacedAt < @end
            """, new { start, end });

        var customers = await conn.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*) FROM dbo.Users u INNER JOIN dbo.Roles r ON r.Id = u.RoleId WHERE r.Name = 'Customer'
            """);

        var lowStock = (await conn.QueryAsync<LowStockRow>(
            """
            SELECT TOP 8 v.Id AS VariantId, p.Name AS ProductName, v.Sku,
                   v.StockQuantity - v.ReservedQuantity AS AvailableStock, v.ReorderLevel
            FROM dbo.ProductVariants v
            INNER JOIN dbo.Products p ON p.Id = v.ProductId
            WHERE v.IsActive = 1 AND v.StockQuantity - v.ReservedQuantity <= v.ReorderLevel
            ORDER BY v.StockQuantity - v.ReservedQuantity
            """)).ToList();

        var trend = (await conn.QueryAsync<TrendRow>(
            """
            SELECT CONVERT(date, PlacedAt) AS D, SUM(GrandTotal) AS Total
            FROM dbo.SalesOrders
            WHERE PlacedAt >= @start AND PlacedAt < @end AND Status NOT IN (7,8)
            GROUP BY CONVERT(date, PlacedAt)
            ORDER BY D
            """, new { start, end })).ToList();

        var statuses = (await conn.QueryAsync<StatusRow>(
            """
            SELECT Status, COUNT(*) AS Count
            FROM dbo.SalesOrders
            WHERE PlacedAt >= @start AND PlacedAt < @end
            GROUP BY Status
            """, new { start, end })).ToList();

        var recent = (await conn.QueryAsync<SalesOrderSummary>(
            """
            SELECT TOP 6 o.Id, o.OrderNumber, o.PlacedAt, o.Status, o.PaymentStatus, o.PaymentMethod, o.GrandTotal,
                   (SELECT ISNULL(SUM(i.Quantity), 0) FROM dbo.SalesOrderItems i WHERE i.OrderId = o.Id) AS ItemCount,
                   (SELECT TOP 1 i.ImageUrl FROM dbo.SalesOrderItems i
                     WHERE i.OrderId = o.Id AND i.ImageUrl IS NOT NULL) AS FirstItemImage
            FROM dbo.SalesOrders o
            ORDER BY o.PlacedAt DESC
            """)).ToList();

        return new DashboardData(
            totals.Sales,
            totals.OrderCount,
            totals.PendingCount,
            customers,
            lowStock,
            trend.Select(t => new ChartRow(t.D.ToString("dd MMM"), t.Total)).ToList(),
            statuses.Select(s => new StatusCountRow(((OrderStatus)s.Status).ToString(), s.Count)).ToList(),
            recent);
    }

    public async Task<ReportData> GetReportAsync(DateTime start, DateTime end, CancellationToken ct = default)
    {
        using var conn = factory.Create();

        var totals = await conn.QuerySingleAsync<ReportTotalsRow>(
            """
            SELECT ISNULL(SUM(CASE WHEN Status NOT IN (7,8) THEN GrandTotal END), 0) AS GrossSales,
                   ISNULL(SUM(CASE WHEN Status NOT IN (7,8) THEN 1 ELSE 0 END), 0) AS OrderCount,
                   ISNULL(SUM(CASE WHEN Status IN (7,8) THEN GrandTotal END), 0) AS Refunded,
                   ISNULL(SUM(CASE WHEN Status IN (7,8) THEN 1 ELSE 0 END), 0) AS RefundCount
            FROM dbo.SalesOrders
            WHERE PlacedAt >= @start AND PlacedAt < @end
            """, new { start, end });

        var trend = (await conn.QueryAsync<TrendRow>(
            """
            SELECT CONVERT(date, PlacedAt) AS D, SUM(GrandTotal) AS Total
            FROM dbo.SalesOrders
            WHERE PlacedAt >= @start AND PlacedAt < @end AND Status NOT IN (7,8)
            GROUP BY CONVERT(date, PlacedAt)
            ORDER BY D
            """, new { start, end })).ToList();

        var top = (await conn.QueryAsync<TopRow>(
            """
            SELECT TOP 10 i.ProductName, i.VariantSize, SUM(i.Quantity) AS Quantity, SUM(i.LineTotal) AS Revenue
            FROM dbo.SalesOrderItems i
            INNER JOIN dbo.SalesOrders o ON o.Id = i.OrderId
            WHERE o.PlacedAt >= @start AND o.PlacedAt < @end AND o.Status NOT IN (7,8)
            GROUP BY i.ProductName, i.VariantSize
            ORDER BY SUM(i.Quantity) DESC
            """, new { start, end })).ToList();

        var payments = (await conn.QueryAsync<PaymentRow>(
            """
            SELECT Method, COUNT(*) AS Count, SUM(Amount) AS Amount
            FROM dbo.Payments
            WHERE Status = 2 AND PaidAt >= @start AND PaidAt < @end
            GROUP BY Method
            """, new { start, end })).ToList();

        var movements = (await conn.QueryAsync<MovementRow>(
            """
            SELECT TOP 20 t.CreatedAt, v.Sku, p.Name AS ProductName, t.Type, t.Quantity, t.BalanceAfter, t.Reference
            FROM dbo.StockTransactions t
            INNER JOIN dbo.ProductVariants v ON v.Id = t.ProductVariantId
            INNER JOIN dbo.Products p ON p.Id = v.ProductId
            WHERE t.CreatedAt >= @start AND t.CreatedAt < @end
            ORDER BY t.CreatedAt DESC
            """, new { start, end })).ToList();

        return new ReportData(
            totals.GrossSales,
            totals.OrderCount,
            totals.Refunded,
            totals.RefundCount,
            trend.Select(t => new ChartRow(t.D.ToString("dd MMM"), t.Total)).ToList(),
            top.Select(t => new TopProductRow(t.ProductName, t.VariantSize, t.Quantity, t.Revenue)).ToList(),
            payments.Select(p => new PaymentBreakdownRow(((PaymentMethod)p.Method).ToString(), p.Count, p.Amount)).ToList(),
            movements.Select(m => new StockMovementRow(
                m.CreatedAt, m.Sku, m.ProductName, ((StockMovementType)m.Type).ToString(),
                m.Quantity, m.BalanceAfter, m.Reference)).ToList());
    }
}
