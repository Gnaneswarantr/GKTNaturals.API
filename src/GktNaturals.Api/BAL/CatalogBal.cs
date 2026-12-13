using System.Text.RegularExpressions;
using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class CatalogBal(ICatalogRepository catalog, SettingsBal settings)
{
    public async Task<CategoryDto[]> CategoriesAsync(CancellationToken ct = default)
    {
        var rows = await catalog.GetCategoriesAsync(true, ct);
        return rows.Select(ToCategoryDto).ToArray();
    }

    public async Task<CategoryDto> CategoryAsync(string slug, CancellationToken ct = default)
    {
        var row = await catalog.GetCategoryBySlugAsync(slug, ct)
                  ?? throw new DomainException("Category not found.", 404);
        return ToCategoryDto(row);
    }

    public async Task<Paginated<ProductCardDto>> ProductsAsync(
        string? category, string? search, string? size, decimal? minPrice, decimal? maxPrice,
        bool? inStock, string? sort, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 48);

        var rows = await catalog.SearchProductsAsync(category, Empty(search), Empty(size), minPrice, maxPrice,
            inStock, sort, page, pageSize, ct);

        var ids = rows.Items.Select(r => r.Id).ToArray();
        var variants = await catalog.GetVariantsForProductsAsync(ids, ct);

        var items = rows.Items.Select(row =>
        {
            var own = variants.Where(v => v.ProductId == row.Id).ToList();
            var cheapest = own.OrderBy(v => v.SalePrice > 0 ? v.SalePrice : v.Mrp).FirstOrDefault();

            return new ProductCardDto(
                row.Id,
                row.Name,
                row.Slug,
                row.CategoryName,
                row.CategorySlug,
                row.ImageUrl,
                cheapest is null ? 0m : cheapest.SalePrice > 0 ? cheapest.SalePrice : cheapest.Mrp,
                cheapest?.Mrp ?? 0m,
                own.Sum(v => v.AvailableStock),
                cheapest?.Size ?? string.Empty,
                cheapest?.Id ?? 0,
                own.Select(v => v.Size).Distinct().OrderBy(s => s).ToArray(),
                row.Rating.HasValue ? Math.Round(row.Rating.Value, 1) : null,
                row.ReviewCount,
                row.IsFeatured);
        }).ToArray();

        return new Paginated<ProductCardDto>(items, rows.Total, page, pageSize);
    }

    public async Task<ProductDetailDto> ProductAsync(string slug, int? userId, CancellationToken ct = default)
    {
        var product = await catalog.GetProductBySlugAsync(slug, ct)
                      ?? throw new DomainException("Product not found.", 404);

        var variants = await catalog.GetVariantsAsync(product.Id, true, ct);
        var images = await catalog.GetImagesAsync([product.Id], ct);
        var reviews = await catalog.GetApprovedReviewsAsync(product.Id, ct);

        var wishlisted = false;
        if (userId.HasValue)
        {
            wishlisted = await catalog.IsWishlistedAsync(userId.Value, product.Id, ct);
        }

        var rating = reviews.Count == 0 ? (decimal?)null : Math.Round(reviews.Average(r => (decimal)r.Rating), 1);

        return new ProductDetailDto(
            product.Id,
            product.Name,
            product.Slug,
            product.CategoryName,
            product.CategorySlug,
            product.ShortDescription,
            product.Description,
            product.Ingredients,
            product.UsageStorage,
            images.Select(i => i.ToDto()).ToArray(),
            variants.Select(v => v.ToDto()).ToArray(),
            rating,
            reviews.Count,
            product.IsActive,
            product.IsFeatured,
            reviews.Select(r => r.ToDto()).ToArray(),
            wishlisted);
    }

    public async Task<ReviewDto[]> ReviewsAsync(int productId, CancellationToken ct = default)
    {
        var reviews = await catalog.GetApprovedReviewsAsync(productId, ct);
        return reviews.Select(r => r.ToDto()).ToArray();
    }

    public async Task SubmitReviewAsync(int userId, int productId, ReviewRequest request, CancellationToken ct = default)
    {
        if (request.Rating is < 1 or > 5)
            throw new DomainException("Choose a rating between 1 and 5 stars.");

        if (string.IsNullOrWhiteSpace(request.Comment) || request.Comment.Trim().Length < 10)
            throw new DomainException("Please write at least a few words about the product.");

        if (!await catalog.ProductExistsAsync(productId, ct))
            throw new DomainException("Product not found.", 404);

        if (await catalog.ReviewExistsAsync(productId, userId, ct))
            throw new DomainException("You have already reviewed this product.", 409);

        var deliveredOrderId = await catalog.GetDeliveredOrderForProductAsync(userId, productId, ct);
        if (deliveredOrderId is null)
            throw new DomainException("Reviews can be submitted once your order has been delivered.");

        await catalog.CreateReviewAsync(new ProductReview
        {
            ProductId = productId,
            UserId = userId,
            OrderId = deliveredOrderId,
            Rating = request.Rating,
            Comment = request.Comment.Trim(),
            Status = ReviewStatus.Pending,
            CreatedAt = DateTime.UtcNow
        }, ct);
    }

    public async Task<ComboDto[]> CombosAsync(CancellationToken ct = default)
    {
        var combos = await catalog.GetCombosAsync(true, true, ct);
        var items = await catalog.GetComboItemsAsync(combos.Select(c => c.Id).ToArray(), ct);

        return combos.Select(combo =>
        {
            var lines = items.Where(i => i.ComboId == combo.Id).ToList();
            var regular = lines.Sum(i => i.Price * i.Quantity);
            var available = lines.Count > 0 && lines.All(i => i.AvailableStock >= i.Quantity);

            return new ComboDto(
                combo.Id,
                combo.Name,
                combo.Slug,
                combo.Description,
                combo.ImageUrl,
                combo.ComboPrice,
                regular,
                Math.Max(0m, regular - combo.ComboPrice),
                available,
                lines.Select(i => new ComboLineDto(i.ProductVariantId, i.ProductName, i.Size, i.Quantity)).ToArray());
        }).ToArray();
    }

    public async Task<BannerDto[]> BannersAsync(CancellationToken ct = default)
    {
        var banners = await catalog.GetBannersAsync(true, true, ct);
        return banners.Select(b => new BannerDto(
            b.Id, b.Title, b.Subtitle, b.DesktopImageUrl, b.MobileImageUrl, b.CtaLabel, b.CtaUrl,
            b.DisplayOrder, b.IsActive, b.StartsAt, b.EndsAt)).ToArray();
    }

    public async Task<StaticPageDto> PageAsync(string slug, CancellationToken ct = default)
    {
        var page = await catalog.GetPageBySlugAsync(slug, ct)
                   ?? throw new DomainException("Page not found.", 404);
        return new StaticPageDto(page.Slug, page.Title, page.BodyHtml);
    }

    public async Task<SettingsDto> StoreInfoAsync(CancellationToken ct = default)
    {
        var all = await settings.GetAllAsync(ct);
        var publicKeys = new[]
        {
            "StoreName", "SupportPhone", "WhatsAppNumber", "SupportEmail", "BusinessAddress", "BusinessHours",
            "FreeDeliveryThreshold", "TaxPercent", "CodEnabled", "UpiEnabled", "DefaultDeliveryFee", "ShippingPolicy"
        };

        return new SettingsDto(all.Where(p => publicKeys.Contains(p.Key))
            .ToDictionary(p => p.Key, p => p.Value));
    }

    public async Task<ServiceabilityDto> ServiceabilityAsync(string pincode, CancellationToken ct = default)
    {
        if (!Regex.IsMatch(pincode, @"^\d{6}$"))
            throw new DomainException("Enter a valid 6-digit PIN code.");

        var zone = await catalog.ResolveZoneAsync(pincode, ct);
        return zone is null
            ? new ServiceabilityDto(false, 0m, 0m, 0, null)
            : new ServiceabilityDto(true, zone.DeliveryFee, zone.FreeDeliveryThreshold, zone.EstimatedDays, zone.Name);
    }

    public async Task ContactAsync(EnquiryRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
            throw new DomainException("Enter your name.");

        if (string.IsNullOrWhiteSpace(request.Phone) || !Regex.IsMatch(request.Phone, @"^[6-9]\d{9}$"))
            throw new DomainException("Enter a valid 10-digit mobile number.");

        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Trim().Length < 10)
            throw new DomainException("Tell us a little more so we can help.");

        if (request.Message.Length > 2000)
            throw new DomainException("Please keep your message under 2000 characters.");

        await catalog.CreateEnquiryAsync(new ContactEnquiry
        {
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Message = request.Message.Trim(),
            Status = EnquiryStatus.New,
            CreatedAt = DateTime.UtcNow
        }, ct);
    }

    private static CategoryDto ToCategoryDto(CategoryRow row) => new(
        row.Id, row.Name, row.Slug, row.Description, row.ImageUrl, row.DisplayOrder, row.IsActive, row.ProductCount);

    private static string? Empty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
