using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class AccountBal(IUserRepository users, IOrderRepository orders, ICatalogRepository catalog)
{
    public async Task<DashboardDto> DashboardAsync(int userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct)
                   ?? throw new DomainException("Account not found.", 404);

        var (total, active, delivered) = await users.GetOrderCountsAsync(userId, ct);
        var wishlistCount = await users.CountWishlistAsync(userId, ct);
        var recent = await orders.ListForUserAsync(userId, null, 1, 4, ct);
        var defaultAddress = await users.GetDefaultAddressAsync(userId, ct);

        return new DashboardDto(
            user.FullName,
            total,
            active,
            delivered,
            wishlistCount,
            recent.Items.Select(o => o.ToSummary()).ToArray(),
            defaultAddress?.ToDto());
    }

    public async Task<AddressDto[]> AddressesAsync(int userId, CancellationToken ct = default)
    {
        var addresses = await users.GetAddressesAsync(userId, ct);
        return addresses.Select(a => a.ToDto()).ToArray();
    }

    public async Task<AddressDto> CreateAddressAsync(int userId, AddressRequest request, CancellationToken ct = default)
    {
        ValidateAddress(request);

        var hasAddresses = await users.HasAddressesAsync(userId, ct);
        var address = ToEntity(userId, request);
        address.IsDefault = request.IsDefault || !hasAddresses;
        address.CreatedAt = DateTime.UtcNow;

        if (address.IsDefault)
        {
            await users.ClearDefaultAddressAsync(userId, null, ct);
        }

        address.Id = await users.CreateAddressAsync(address, ct);
        return address.ToDto();
    }

    public async Task<AddressDto> UpdateAddressAsync(int userId, int id, AddressRequest request, CancellationToken ct = default)
    {
        ValidateAddress(request);

        var address = await users.GetAddressAsync(id, userId, ct)
                      ?? throw new DomainException("Address not found.", 404);

        address.RecipientName = request.RecipientName.Trim();
        address.Phone = request.Phone.Trim();
        address.Line1 = request.Line1.Trim();
        address.Line2 = request.Line2?.Trim();
        address.Landmark = request.Landmark?.Trim();
        address.City = request.City.Trim();
        address.State = request.State.Trim();
        address.Pincode = request.Pincode.Trim();

        if (request.IsDefault)
        {
            await users.ClearDefaultAddressAsync(userId, id, ct);
            address.IsDefault = true;
        }

        await users.UpdateAddressAsync(address, ct);
        return address.ToDto();
    }

    public async Task DeleteAddressAsync(int userId, int id, CancellationToken ct = default)
    {
        var address = await users.GetAddressAsync(id, userId, ct)
                      ?? throw new DomainException("Address not found.", 404);

        await users.DeleteAddressAsync(id, ct);

        if (address.IsDefault)
        {
            var remaining = await users.GetAddressesAsync(userId, ct);
            var next = remaining.OrderByDescending(a => a.Id).FirstOrDefault();
            if (next is not null) await users.SetDefaultAddressAsync(next.Id, ct);
        }
    }

    public async Task<WishlistItemDto[]> WishlistAsync(int userId, CancellationToken ct = default)
    {
        var items = await users.GetWishlistAsync(userId, ct);
        if (items.Count == 0) return [];

        var productIds = items.Select(i => i.ProductId).Distinct().ToArray();
        var variants = await catalog.GetVariantsForProductsAsync(productIds, ct);
        var images = await catalog.GetImagesAsync(productIds, ct);

        var result = new List<WishlistItemDto>();
        foreach (var item in items)
        {
            var product = await catalog.GetProductByIdAsync(item.ProductId, ct);
            if (product is null) continue;

            var productVariants = variants.Where(v => v.ProductId == product.Id).ToList();
            var variant = productVariants
                .OrderBy(v => v.SalePrice > 0 ? v.SalePrice : v.Mrp)
                .FirstOrDefault();

            result.Add(new WishlistItemDto(
                product.Id,
                product.Name,
                product.Slug,
                images.FirstOrDefault(i => i.ProductId == product.Id)?.Url,
                variant is null ? 0m : variant.SalePrice > 0 ? variant.SalePrice : variant.Mrp,
                variant is not null && variant.AvailableStock > 0));
        }

        return result.ToArray();
    }

    public async Task AddWishlistAsync(int userId, int productId, CancellationToken ct = default)
    {
        if (!await catalog.ProductExistsAsync(productId, ct))
            throw new DomainException("Product not found.", 404);

        await users.AddWishlistAsync(userId, productId, ct);
    }

    public async Task RemoveWishlistAsync(int userId, int productId, CancellationToken ct = default)
    {
        await users.RemoveWishlistAsync(userId, productId, ct);
    }

    public static void ValidateAddress(AddressRequest a)
    {
        if (string.IsNullOrWhiteSpace(a.RecipientName)) throw new DomainException("Recipient name is required.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(a.Phone ?? string.Empty, @"^[6-9]\d{9}$"))
            throw new DomainException("Enter a valid 10-digit Indian mobile number.");
        if (string.IsNullOrWhiteSpace(a.Line1)) throw new DomainException("Address line 1 is required.");
        if (string.IsNullOrWhiteSpace(a.City)) throw new DomainException("City is required.");
        if (string.IsNullOrWhiteSpace(a.State)) throw new DomainException("State is required.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(a.Pincode ?? string.Empty, @"^\d{6}$"))
            throw new DomainException("Enter a valid 6-digit PIN code.");
    }

    private static CustomerAddress ToEntity(int userId, AddressRequest request) => new()
    {
        UserId = userId,
        RecipientName = request.RecipientName.Trim(),
        Phone = request.Phone.Trim(),
        Line1 = request.Line1.Trim(),
        Line2 = request.Line2?.Trim(),
        Landmark = request.Landmark?.Trim(),
        City = request.City.Trim(),
        State = request.State.Trim(),
        Pincode = request.Pincode.Trim(),
        IsDefault = request.IsDefault
    };
}
