using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;

namespace GktNaturals.Api.BAL;

public class AdminReportBal(IReportRepository reports)
{
    public async Task<AdminDashboardDto> DashboardAsync(
        DateTime? from, DateTime? to, CancellationToken ct = default)
    {
        var (start, end) = Range(from, to);
        var data = await reports.GetDashboardAsync(start, end, ct);

        return new AdminDashboardDto(
            data.Sales,
            data.OrderCount,
            data.PendingCount,
            data.CustomerCount,
            data.LowStock.Count,
            data.OrderCount == 0 ? 0m : Math.Round(data.Sales / data.OrderCount, 2),
            data.Trend.Select(t => new ChartPointDto(t.Label, t.Value)).ToArray(),
            data.Statuses.Select(s => new StatusCountDto(s.Status, s.Count)).ToArray(),
            data.RecentOrders.Select(o => o.ToSummary()).ToArray(),
            data.LowStock.Select(l => new LowStockDto(
                l.VariantId, l.ProductName, l.Sku, l.AvailableStock, l.ReorderLevel)).ToArray());
    }

    public async Task<ReportDto> ReportAsync(DateTime? from, DateTime? to, CancellationToken ct = default)
    {
        var (start, end) = Range(from, to);
        var data = await reports.GetReportAsync(start, end, ct);

        return new ReportDto(
            data.GrossSales,
            data.GrossSales - data.Refunded,
            data.OrderCount,
            data.OrderCount == 0 ? 0m : Math.Round(data.GrossSales / data.OrderCount, 2),
            data.RefundCount,
            data.Trend.Select(t => new ChartPointDto(t.Label, t.Value)).ToArray(),
            data.TopProducts.Select(p => new TopProductDto(p.Name, p.Size, p.Quantity, p.Revenue)).ToArray(),
            data.Payments.Select(p => new PaymentBreakdownDto(p.Method, p.Count, p.Amount)).ToArray(),
            data.Movements.Select(m => new StockMovementDto(
                m.Date, m.Sku, m.ProductName, m.Type, m.Quantity, m.BalanceAfter, m.Reference)).ToArray());
    }

    private static (DateTime Start, DateTime End) Range(DateTime? from, DateTime? to)
    {
        var end = (to ?? DateTime.UtcNow).Date.AddDays(1);
        var start = (from ?? end.AddDays(-30)).Date;
        return (start, end);
    }
}
