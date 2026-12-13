using System.Text.Json;
using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.DAL;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public record QuoteLine(
    int CartLineId,
    int? VariantId,
    int? ComboId,
    string ProductName,
    string VariantSize,
    string Sku,
    string? ImageUrl,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    int AvailableStock,
    string? ComboComponents,
    string? Note);

public record QuoteResult(
    List<QuoteLine> Lines,
    decimal SubTotal,
    decimal DiscountTotal,
    decimal DeliveryFee,
    decimal TaxTotal,
    decimal GrandTotal,
    string? CouponCode,
    string? CouponMessage,
    int ItemCount,
    decimal FreeDeliveryThreshold,
    decimal? AmountForFreeDelivery);

/// <summary>Every cart/checkout amount is calculated here; the browser only displays these values.</summary>
public class PricingBal(ICartRepository carts, ICatalogRepository catalog, SettingsBal settings)
{
    public Task<ZoneRow?> ResolveZoneAsync(string pincode, CancellationToken ct = default) =>
        catalog.ResolveZoneAsync(pincode.Trim(), ct);

    public async Task<QuoteResult> QuoteAsync(
        int cartId, string? pincode, string? couponCode, int? userId, CancellationToken ct = default)
    {
        var config = await settings.GetAllAsync(ct);
        var taxPercent = SettingsBal.ParseDecimal(config.GetValueOrDefault("TaxPercent"), 5m);

        var rows = await carts.GetLinesAsync(cartId, ct);
        var comboIds = rows.Where(r => r.ComboId.HasValue).Select(r => r.ComboId!.Value).Distinct().ToArray();
        var components = await catalog.GetComboItemsAsync(comboIds, ct);

        var lines = new List<QuoteLine>();
        var hasBlockingIssue = false;

        foreach (var row in rows)
        {
            if (row.VariantId is int variantId)
            {
                var price = row.UnitPrice ?? 0m;
                string? note = null;
                if (!row.VariantActive || !row.ProductActive) note = "Currently unavailable";
                else if (row.AvailableStock < row.Quantity)
                    note = row.AvailableStock <= 0 ? "Out of stock" : $"Only {row.AvailableStock} left";
                if (note is not null) hasBlockingIssue = true;

                lines.Add(new QuoteLine(
                    row.Id, variantId, null, row.ProductName ?? string.Empty, row.Size ?? string.Empty,
                    row.Sku ?? string.Empty, row.ImageUrl, Money.Round(price), row.Quantity,
                    Money.Round(price * row.Quantity), row.AvailableStock, null, note));
            }
            else if (row.ComboId is int comboId)
            {
                var items = components.Where(c => c.ComboId == comboId).ToList();
                var comboPrice = row.ComboPrice ?? 0m;
                var available = items.Count > 0 && items.All(c => c.AvailableStock >= c.Quantity * row.Quantity);

                string? note = null;
                if (!row.ComboActive) note = "Combo unavailable";
                else if (!available) note = "One or more items in this combo are out of stock";
                if (note is not null) hasBlockingIssue = true;

                var payload = items.Select(c => new
                {
                    name = c.ProductName,
                    size = c.Size,
                    sku = c.Sku,
                    quantity = c.Quantity
                }).ToArray();

                lines.Add(new QuoteLine(
                    row.Id, null, comboId, row.ComboName ?? "Combo", $"{items.Count} items",
                    $"COMBO-{comboId:D4}", row.ImageUrl, Money.Round(comboPrice), row.Quantity,
                    Money.Round(comboPrice * row.Quantity), available ? row.Quantity : 0,
                    JsonSerializer.Serialize(payload), note));
            }
        }

        var subTotal = Money.Round(lines.Sum(l => l.LineTotal));
        var discount = 0m;
        string? couponMessage = null;
        string? appliedCode = null;

        if (!string.IsNullOrWhiteSpace(couponCode))
        {
            var (coupon, couponDiscount, message) =
                await EvaluateCouponAsync(couponCode, subTotal, userId, hasBlockingIssue, ct);
            couponMessage = message;
            if (coupon is not null)
            {
                discount = couponDiscount;
                appliedCode = coupon.Code;
            }
        }

        var afterDiscount = Math.Max(0m, subTotal - discount);
        var threshold = SettingsBal.ParseDecimal(config.GetValueOrDefault("FreeDeliveryThreshold"), 999m);
        var defaultFee = SettingsBal.ParseDecimal(config.GetValueOrDefault("DefaultDeliveryFee"), 49m);

        var deliveryFee = 0m;
        if (!string.IsNullOrWhiteSpace(pincode))
        {
            var zone = await ResolveZoneAsync(pincode, ct);
            deliveryFee = zone is null ? 0m : afterDiscount >= zone.FreeDeliveryThreshold ? 0m : zone.DeliveryFee;
        }
        else if (lines.Count > 0)
        {
            deliveryFee = afterDiscount >= threshold ? 0m : defaultFee;
        }

        var tax = Money.Round(afterDiscount * taxPercent / 100m);
        var grandTotal = Money.Round(afterDiscount + deliveryFee + tax);

        return new QuoteResult(
            lines,
            subTotal,
            Money.Round(discount),
            Money.Round(deliveryFee),
            tax,
            grandTotal,
            appliedCode,
            couponMessage,
            lines.Sum(l => l.Quantity),
            threshold,
            Math.Max(0m, Money.Round(threshold - afterDiscount)));
    }

    public async Task<(Coupon? Coupon, decimal Discount, string? Message)> EvaluateCouponAsync(
        string code, decimal subTotal, int? userId, bool hasBlockingIssue, CancellationToken ct = default)
    {
        var normalised = code.Trim().ToUpperInvariant();
        var coupon = await catalog.GetCouponByCodeAsync(normalised, ct);
        if (coupon is null) return (null, 0m, "Coupon code not found.");
        if (!coupon.IsActive) return (null, 0m, "This coupon is no longer active.");

        var now = DateTime.UtcNow;
        if (coupon.StartsAt > now) return (null, 0m, "This coupon is not active yet.");
        if (coupon.EndsAt.HasValue && coupon.EndsAt.Value < now) return (null, 0m, "This coupon has expired.");
        if (hasBlockingIssue) return (null, 0m, "Fix unavailable items before applying a coupon.");
        if (subTotal < coupon.MinimumOrderAmount)
            return (null, 0m, $"Add items worth ₹{coupon.MinimumOrderAmount - subTotal:0.##} more to use this coupon.");

        if (coupon.UsageLimit.HasValue)
        {
            var used = await catalog.CountCouponUsageAsync(coupon.Id, null, ct);
            if (used >= coupon.UsageLimit.Value) return (null, 0m, "This coupon has reached its usage limit.");
        }

        if (userId.HasValue && coupon.PerCustomerLimit.HasValue)
        {
            var mine = await catalog.CountCouponUsageAsync(coupon.Id, userId.Value, ct);
            if (mine >= coupon.PerCustomerLimit.Value) return (null, 0m, "You have already used this coupon.");
        }

        var discount = coupon.Type == CouponType.Percentage
            ? subTotal * coupon.Value / 100m
            : coupon.Value;

        if (coupon.MaxDiscountAmount.HasValue && discount > coupon.MaxDiscountAmount.Value)
            discount = coupon.MaxDiscountAmount.Value;

        if (discount > subTotal) discount = subTotal;

        return (coupon, Money.Round(discount), discount > 0 ? null : "This coupon does not apply to your cart.");
    }
}
