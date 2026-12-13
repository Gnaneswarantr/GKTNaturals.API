using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class CartBal(ICartRepository carts, ICatalogRepository catalog, PricingBal pricing)
{
    public async Task<Cart> GetOrCreateAsync(int? userId, string? cartKey, CancellationToken ct = default)
    {
        Cart? cart = null;

        if (userId.HasValue)
        {
            cart = await carts.GetByUserIdAsync(userId.Value, ct);
        }

        if (cart is null && !string.IsNullOrWhiteSpace(cartKey))
        {
            cart = await carts.GetByKeyAsync(cartKey!, ct);
            if (cart is not null && userId.HasValue && cart.UserId is null)
            {
                await carts.ClaimAsync(cart.Id, userId.Value, ct);
                cart.UserId = userId.Value;
            }
        }

        if (cart is null)
        {
            var key = string.IsNullOrWhiteSpace(cartKey) ? Guid.NewGuid().ToString("N") : cartKey!;
            cart = await carts.CreateAsync(key, userId, ct);
        }

        return cart;
    }

    public async Task<CartDto> GetAsync(int? userId, string? cartKey, string? pincode, CancellationToken ct = default)
    {
        var cart = await GetOrCreateAsync(userId, cartKey, ct);
        return await ToDtoAsync(cart, pincode, userId, ct);
    }

    public async Task<CartDto> AddItemAsync(
        int? userId, string? cartKey, AddCartItemRequest request, string? pincode, CancellationToken ct = default)
    {
        if (request.Quantity <= 0) throw new DomainException("Quantity must be at least 1.");
        if (request.VariantId is null && request.ComboId is null)
            throw new DomainException("Select a product or combo.");

        var cart = await GetOrCreateAsync(userId, cartKey, ct);
        var existing = await carts.GetLinesAsync(cart.Id, ct);

        if (request.VariantId is int variantId)
        {
            var variant = await catalog.GetVariantByIdAsync(variantId, ct);
            var product = variant is null ? null : await catalog.GetProductByIdAsync(variant.ProductId, ct);

            if (variant is null || !variant.IsActive || product is null || !product.IsActive)
                throw new DomainException("This product is not available.", 404);

            var inCart = existing.FirstOrDefault(l => l.VariantId == variantId)?.Quantity ?? 0;
            var requested = inCart + request.Quantity;

            if (requested > variant.AvailableStock)
                throw new DomainException(variant.AvailableStock == 0
                    ? "This pack size is out of stock."
                    : $"Only {variant.AvailableStock} left in stock.");

            await carts.AddItemAsync(cart.Id, variantId, null, request.Quantity, ct);
        }
        else if (request.ComboId is int comboId)
        {
            var combo = await catalog.GetComboByIdAsync(comboId, ct);
            if (combo is null || !combo.IsActive) throw new DomainException("This combo is not available.", 404);

            var items = await catalog.GetComboItemsAsync([comboId], ct);
            var maxCombos = items.Count == 0
                ? 0
                : items.Min(i => i.AvailableStock / Math.Max(1, i.Quantity));

            var inCart = existing.FirstOrDefault(l => l.ComboId == comboId)?.Quantity ?? 0;
            var requested = inCart + request.Quantity;

            if (requested > maxCombos)
                throw new DomainException(maxCombos == 0
                    ? "One or more items in this combo are out of stock."
                    : $"Only {maxCombos} of this combo can be added.");

            await carts.AddItemAsync(cart.Id, null, comboId, request.Quantity, ct);
        }

        await carts.TouchAsync(cart.Id, ct);
        var updated = await carts.GetByIdAsync(cart.Id, ct) ?? cart;
        return await ToDtoAsync(updated, pincode, userId, ct);
    }

    public async Task<CartDto> UpdateItemAsync(
        int? userId, string? cartKey, int itemId, int quantity, string? pincode, CancellationToken ct = default)
    {
        var cart = await GetOrCreateAsync(userId, cartKey, ct);
        var lines = await carts.GetLinesAsync(cart.Id, ct);
        var line = lines.FirstOrDefault(l => l.Id == itemId)
                   ?? throw new DomainException("Cart item not found.", 404);

        if (quantity <= 0)
        {
            await carts.DeleteItemAsync(itemId, ct);
        }
        else
        {
            var max = await MaxPurchasableAsync(line, ct);
            if (quantity > max)
                throw new DomainException(max == 0 ? "This item is out of stock." : $"Only {max} available.");
            await carts.UpdateQuantityAsync(itemId, quantity, ct);
        }

        await carts.TouchAsync(cart.Id, ct);
        return await ToDtoAsync(cart, pincode, userId, ct);
    }

    public async Task<CartDto> RemoveItemAsync(
        int? userId, string? cartKey, int itemId, string? pincode, CancellationToken ct = default)
    {
        var cart = await GetOrCreateAsync(userId, cartKey, ct);
        var lines = await carts.GetLinesAsync(cart.Id, ct);
        if (lines.All(l => l.Id != itemId)) throw new DomainException("Cart item not found.", 404);

        await carts.DeleteItemAsync(itemId, ct);
        await carts.TouchAsync(cart.Id, ct);
        return await ToDtoAsync(cart, pincode, userId, ct);
    }

    public async Task<CartDto> ApplyCouponAsync(
        int? userId, string? cartKey, string? code, string? pincode, CancellationToken ct = default)
    {
        var cart = await GetOrCreateAsync(userId, cartKey, ct);

        if (string.IsNullOrWhiteSpace(code))
        {
            await carts.SetCouponAsync(cart.Id, null, ct);
            return await ToDtoAsync(cart, pincode, userId, ct);
        }

        var quote = await pricing.QuoteAsync(cart.Id, pincode, code, userId, ct);
        if (quote.CouponCode is null)
        {
            await carts.SetCouponAsync(cart.Id, null, ct);
            var dto = await ToDtoAsync(cart, pincode, userId, ct);
            throw new CouponRejectedException(quote.CouponMessage ?? "This coupon cannot be applied.", dto);
        }

        await carts.SetCouponAsync(cart.Id, quote.CouponCode, ct);
        return await ToDtoAsync(cart, pincode, userId, ct);
    }

    public async Task<Cart> MergeAsync(int userId, string? cartKey, CancellationToken ct = default)
    {
        var userCart = await carts.GetByUserIdAsync(userId, ct);

        if (!string.IsNullOrWhiteSpace(cartKey))
        {
            var guestCart = await carts.GetByKeyAsync(cartKey!, ct);
            if (guestCart is not null && guestCart.UserId is null)
            {
                if (userCart is null)
                {
                    await carts.ClaimAsync(guestCart.Id, userId, ct);
                    guestCart.UserId = userId;
                    userCart = guestCart;
                }
                else if (guestCart.Id != userCart.Id)
                {
                    var guestLines = await carts.GetLinesAsync(guestCart.Id, ct);
                    foreach (var line in guestLines)
                    {
                        await carts.AddItemAsync(userCart.Id, line.VariantId, line.ComboId, line.Quantity, ct);
                    }

                    await carts.DeleteAsync(guestCart.Id, ct);
                }
            }
        }

        return userCart ?? await GetOrCreateAsync(userId, null, ct);
    }

    public async Task<CartDto> ToDtoAsync(Cart cart, string? pincode, int? userId, CancellationToken ct = default)
    {
        var quote = await pricing.QuoteAsync(cart.Id, pincode, cart.CouponCode, userId, ct);

        var items = quote.Lines.Select(line => new CartLineDto(
            line.CartLineId,
            line.VariantId.HasValue ? "variant" : "combo",
            line.VariantId,
            line.ComboId,
            line.ProductName,
            line.VariantSize,
            line.ImageUrl,
            line.UnitPrice,
            line.Quantity,
            line.LineTotal,
            line.AvailableStock,
            line.Note)).ToArray();

        return new CartDto(
            cart.CartKey,
            items,
            quote.SubTotal,
            quote.DiscountTotal,
            quote.DeliveryFee,
            quote.TaxTotal,
            quote.GrandTotal,
            quote.CouponCode,
            quote.CouponMessage,
            quote.ItemCount,
            quote.FreeDeliveryThreshold,
            quote.AmountForFreeDelivery);
    }

    private async Task<int> MaxPurchasableAsync(CartLineRow line, CancellationToken ct)
    {
        if (line.VariantId.HasValue) return Math.Max(0, line.AvailableStock);
        if (line.ComboId is int comboId)
        {
            var items = await catalog.GetComboItemsAsync([comboId], ct);
            return items.Count == 0 ? 0 : items.Min(i => i.Quantity == 0 ? 0 : i.AvailableStock / i.Quantity);
        }

        return 0;
    }
}

/// <summary>A rejected coupon carries the refreshed cart so the client can still render it.</summary>
public class CouponRejectedException(string message, CartDto cart) : Exception(message)
{
    public CartDto Cart { get; } = cart;
}
