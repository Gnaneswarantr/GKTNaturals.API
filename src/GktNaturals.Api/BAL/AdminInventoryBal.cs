using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class AdminInventoryBal(IInventoryRepository inventory)
{
    public async Task<InventoryPage> GetAsync(
        string? search, bool? lowStock, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var rows = await inventory.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(), lowStock, page, pageSize, ct);
        var summary = await inventory.SummaryAsync(ct);

        var items = rows.Items.Select(r => new StockRowDto(
            r.VariantId, r.ProductId, r.ProductName, r.CategoryName, r.Sku, r.Size,
            r.StockQuantity, r.ReservedQuantity, r.AvailableStock, r.ReorderLevel, r.IsActive)).ToArray();

        return new InventoryPage(
            new InventorySummaryDto(summary.TotalSkus, summary.LowStock, summary.OutOfStock, summary.OnHand, summary.Reserved),
            new Paginated<StockRowDto>(items, rows.Total, page, pageSize));
    }

    public async Task<StockRowDto> AdjustAsync(
        StockAdjustRequest request, int? actorId, CancellationToken ct = default)
    {
        if (!Enum.TryParse<StockMovementType>(request.MovementType, true, out var type) || type is StockMovementType.Sale)
            throw new DomainException("Choose a movement type: Receipt, Adjustment, Release or Return.");

        if (request.Quantity == 0) throw new DomainException("Quantity cannot be zero.");

        var variant = await inventory.GetVariantAsync(request.VariantId, ct)
                      ?? throw new DomainException("SKU not found.", 404);

        var delta = type == StockMovementType.Adjustment && request.Quantity < 0
            ? request.Quantity
            : Math.Abs(request.Quantity);

        if (!await inventory.TryAdjustStockAsync(variant.VariantId, delta, ct))
            throw new DomainException("This adjustment would make stock negative.");

        var balance = await inventory.GetStockAsync(variant.VariantId, ct);

        await inventory.AddTransactionAsync(new StockTransaction
        {
            ProductVariantId = variant.VariantId,
            Type = type,
            Quantity = delta,
            BalanceAfter = balance,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? "Manual adjustment" : request.Reason.Trim(),
            Reference = request.Reference?.Trim(),
            UserId = actorId,
            CreatedAt = DateTime.UtcNow
        }, ct);

        return new StockRowDto(
            variant.VariantId, variant.ProductId, variant.ProductName, variant.CategoryName, variant.Sku,
            variant.Size, balance, variant.ReservedQuantity, balance - variant.ReservedQuantity,
            variant.ReorderLevel, variant.IsActive);
    }

    public async Task<StockMovementDto[]> HistoryAsync(
        int? variantId, int take, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 200);
        var rows = await inventory.HistoryAsync(variantId, take, ct);

        return rows.Select(t => new StockMovementDto(
            t.CreatedAt, t.Sku, t.ProductName, t.Type.ToString(), t.Quantity, t.BalanceAfter, t.Reference)).ToArray();
    }
}
