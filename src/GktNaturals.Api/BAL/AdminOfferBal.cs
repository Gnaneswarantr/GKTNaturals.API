using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class AdminOfferBal(ICatalogRepository catalog, ISettingsRepository settings)
{
    // ---------------- Coupons ----------------

    public async Task<CouponDto[]> CouponsAsync(CancellationToken ct = default)
    {
        var coupons = await catalog.GetCouponsAsync(ct);
        var result = new List<CouponDto>();

        foreach (var coupon in coupons)
        {
            var usage = await catalog.CountCouponUsageAsync(coupon.Id, null, ct);
            result.Add(ToDto(coupon, usage));
        }

        return result.ToArray();
    }

    public async Task<CouponDto> CreateCouponAsync(CouponRequest request, CancellationToken ct = default)
    {
        var error = ValidateCoupon(request);
        if (error is not null) throw new DomainException(error);

        var code = request.Code.Trim().ToUpperInvariant();
        if (await catalog.CouponCodeExistsAsync(code, null, ct))
            throw new DomainException("A coupon with this code already exists.", 409);

        if (!Enum.TryParse<CouponType>(request.Type, true, out var type))
            throw new DomainException("Coupon type must be Percentage or Fixed.");

        var coupon = new Coupon
        {
            Code = code,
            Description = request.Description?.Trim(),
            Type = type,
            Value = request.Value,
            MinimumOrderAmount = request.MinimumOrderAmount,
            MaxDiscountAmount = request.MaxDiscountAmount,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            UsageLimit = request.UsageLimit,
            PerCustomerLimit = request.PerCustomerLimit,
            IsActive = request.IsActive
        };

        coupon.Id = await catalog.CreateCouponAsync(coupon, ct);
        return ToDto(coupon, 0);
    }

    public async Task<CouponDto> UpdateCouponAsync(int id, CouponRequest request, CancellationToken ct = default)
    {
        var coupon = await catalog.GetCouponByIdAsync(id, ct)
                     ?? throw new DomainException("Coupon not found.", 404);

        var error = ValidateCoupon(request);
        if (error is not null) throw new DomainException(error);

        var code = request.Code.Trim().ToUpperInvariant();
        if (await catalog.CouponCodeExistsAsync(code, id, ct))
            throw new DomainException("A coupon with this code already exists.", 409);

        if (!Enum.TryParse<CouponType>(request.Type, true, out var type))
            throw new DomainException("Coupon type must be Percentage or Fixed.");

        coupon.Code = code;
        coupon.Description = request.Description?.Trim();
        coupon.Type = type;
        coupon.Value = request.Value;
        coupon.MinimumOrderAmount = request.MinimumOrderAmount;
        coupon.MaxDiscountAmount = request.MaxDiscountAmount;
        coupon.StartsAt = request.StartsAt;
        coupon.EndsAt = request.EndsAt;
        coupon.UsageLimit = request.UsageLimit;
        coupon.PerCustomerLimit = request.PerCustomerLimit;
        coupon.IsActive = request.IsActive;

        await catalog.UpdateCouponAsync(coupon, ct);
        var usage = await catalog.CountCouponUsageAsync(id, null, ct);
        return ToDto(coupon, usage);
    }

    public async Task DeactivateCouponAsync(int id, CancellationToken ct = default)
    {
        _ = await catalog.GetCouponByIdAsync(id, ct) ?? throw new DomainException("Coupon not found.", 404);
        await catalog.DeactivateCouponAsync(id, ct);
    }

    private static string? ValidateCoupon(CouponRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code)) return "Coupon code is required.";
        if (request.Value <= 0) return "Discount value must be greater than zero.";
        if (string.Equals(request.Type, "Percentage", StringComparison.OrdinalIgnoreCase) && request.Value > 100)
            return "Percentage discount cannot exceed 100%.";
        if (request.MinimumOrderAmount < 0) return "Minimum order amount cannot be negative.";
        if (request.MaxDiscountAmount is < 0) return "Maximum discount cannot be negative.";
        if (request.EndsAt.HasValue && request.EndsAt.Value < request.StartsAt)
            return "End date must be after the start date.";
        if (request.UsageLimit is <= 0) return "Usage limit must be at least 1.";
        if (request.PerCustomerLimit is <= 0) return "Per-customer limit must be at least 1.";
        return null;
    }

    private static CouponDto ToDto(Coupon coupon, int usage) => new(
        coupon.Id, coupon.Code, coupon.Description, coupon.Type.ToString(), coupon.Value,
        coupon.MinimumOrderAmount, coupon.MaxDiscountAmount, coupon.StartsAt, coupon.EndsAt,
        coupon.UsageLimit, coupon.PerCustomerLimit, coupon.IsActive, usage);

    // ---------------- Combos ----------------

    public async Task<ComboDto[]> CombosAsync(CancellationToken ct = default)
    {
        var combos = await catalog.GetCombosAsync(false, false, ct);
        var items = await catalog.GetComboItemsAsync(combos.Select(c => c.Id).ToArray(), ct);

        return combos.Select(combo =>
        {
            var lines = items.Where(i => i.ComboId == combo.Id).ToList();
            var regular = lines.Sum(i => i.Price * i.Quantity);

            return new ComboDto(
                combo.Id, combo.Name, combo.Slug, combo.Description, combo.ImageUrl, combo.ComboPrice, regular,
                Math.Max(0m, regular - combo.ComboPrice),
                lines.Count > 0 && lines.All(i => i.AvailableStock >= i.Quantity),
                lines.Select(i => new ComboLineDto(i.ProductVariantId, i.ProductName, i.Size, i.Quantity)).ToArray());
        }).ToArray();
    }

    public async Task<int> CreateComboAsync(ComboRequest request, CancellationToken ct = default)
    {
        var error = await ValidateComboAsync(request, ct);
        if (error is not null) throw new DomainException(error);

        var slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug!);
        if (await catalog.ComboSlugExistsAsync(slug, null, ct))
            throw new DomainException("A combo with this slug already exists.", 409);

        var combo = new Combo
        {
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            ImageUrl = request.ImageUrl?.Trim(),
            ComboPrice = request.ComboPrice,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            IsActive = request.IsActive
        };

        var items = request.Items
            .Select(i => new ComboItem { ProductVariantId = i.ProductVariantId, Quantity = i.Quantity })
            .ToList();

        return await catalog.CreateComboAsync(combo, items, ct);
    }

    public async Task UpdateComboAsync(int id, ComboRequest request, CancellationToken ct = default)
    {
        _ = await catalog.GetComboByIdAsync(id, ct)
            ?? throw new DomainException("Combo not found.", 404);

        var error = await ValidateComboAsync(request, ct);
        if (error is not null) throw new DomainException(error);

        var slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug!);
        if (await catalog.ComboSlugExistsAsync(slug, id, ct))
            throw new DomainException("A combo with this slug already exists.", 409);

        var combo = new Combo
        {
            Id = id,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            ImageUrl = request.ImageUrl?.Trim(),
            ComboPrice = request.ComboPrice,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            IsActive = request.IsActive
        };

        var items = request.Items
            .Select(i => new ComboItem { ComboId = id, ProductVariantId = i.ProductVariantId, Quantity = i.Quantity })
            .ToList();

        await catalog.UpdateComboAsync(combo, items, ct);
    }

    public async Task DeactivateComboAsync(int id, CancellationToken ct = default)
    {
        _ = await catalog.GetComboByIdAsync(id, ct) ?? throw new DomainException("Combo not found.", 404);
        await catalog.DeactivateComboAsync(id, ct);
    }

    private async Task<string?> ValidateComboAsync(ComboRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return "Combo name is required.";
        if (request.ComboPrice <= 0) return "Combo price must be greater than zero.";
        if (request.Items.Length == 0) return "Add at least one pack size to the combo.";
        if (request.Items.Any(i => i.Quantity <= 0)) return "Component quantities must be at least 1.";
        if (request.EndsAt.HasValue && request.StartsAt.HasValue && request.EndsAt < request.StartsAt)
            return "End date must be after the start date.";

        var variantIds = request.Items.Select(i => i.ProductVariantId).Distinct().ToArray();
        var found = await catalog.CountVariantsAsync(variantIds, ct);
        if (found != variantIds.Length) return "One or more selected pack sizes no longer exist.";

        return null;
    }

    // ---------------- Banners ----------------

    public async Task<BannerDto[]> BannersAsync(CancellationToken ct = default)
    {
        var banners = await catalog.GetBannersAsync(false, false, ct);
        return banners.Select(b => new BannerDto(
            b.Id, b.Title, b.Subtitle, b.DesktopImageUrl, b.MobileImageUrl, b.CtaLabel, b.CtaUrl,
            b.DisplayOrder, b.IsActive, b.StartsAt, b.EndsAt)).ToArray();
    }

    public async Task<int> CreateBannerAsync(BannerRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) throw new DomainException("Banner title is required.");

        var banner = new Banner
        {
            Title = request.Title.Trim(),
            Subtitle = request.Subtitle?.Trim(),
            DesktopImageUrl = request.DesktopImageUrl?.Trim(),
            MobileImageUrl = request.MobileImageUrl?.Trim(),
            CtaLabel = request.CtaLabel?.Trim(),
            CtaUrl = request.CtaUrl?.Trim(),
            DisplayOrder = request.DisplayOrder,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            IsActive = request.IsActive
        };

        return await catalog.CreateBannerAsync(banner, ct);
    }

    public async Task UpdateBannerAsync(int id, BannerRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) throw new DomainException("Banner title is required.");

        var banners = await catalog.GetBannersAsync(false, false, ct);
        var existing = banners.FirstOrDefault(b => b.Id == id)
                       ?? throw new DomainException("Banner not found.", 404);

        existing.Title = request.Title.Trim();
        existing.Subtitle = request.Subtitle?.Trim();
        existing.DesktopImageUrl = request.DesktopImageUrl?.Trim();
        existing.MobileImageUrl = request.MobileImageUrl?.Trim();
        existing.CtaLabel = request.CtaLabel?.Trim();
        existing.CtaUrl = request.CtaUrl?.Trim();
        existing.DisplayOrder = request.DisplayOrder;
        existing.StartsAt = request.StartsAt;
        existing.EndsAt = request.EndsAt;
        existing.IsActive = request.IsActive;

        await catalog.UpdateBannerAsync(existing, ct);
    }

    public async Task DeleteBannerAsync(int id, CancellationToken ct = default)
    {
        if (!await catalog.DeleteBannerAsync(id, ct)) throw new DomainException("Banner not found.", 404);
    }

    // ---------------- Pages ----------------

    public async Task<AdminPageListItem[]> PagesAsync(CancellationToken ct = default)
    {
        var pages = await catalog.GetPagesAsync(ct);
        return pages.Select(p => new AdminPageListItem(p.Id, p.Slug, p.Title, p.IsPublished, p.UpdatedAt)).ToArray();
    }

    public async Task<AdminPageDetail> PageAsync(int id, CancellationToken ct = default)
    {
        var page = await catalog.GetPageByIdAsync(id, ct)
                   ?? throw new DomainException("Page not found.", 404);
        return new AdminPageDetail(page.Id, page.Slug, page.Title, page.BodyHtml, page.IsPublished, page.UpdatedAt);
    }

    public async Task<int> CreatePageAsync(StaticPageRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) throw new DomainException("Page title is required.");

        var slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Title : request.Slug!);
        if (await catalog.PageSlugExistsAsync(slug, null, ct))
            throw new DomainException("A page with this slug already exists.", 409);

        var page = new StaticPage
        {
            Slug = slug,
            Title = request.Title.Trim(),
            BodyHtml = request.BodyHtml ?? string.Empty,
            IsPublished = request.IsPublished,
            UpdatedAt = DateTime.UtcNow
        };

        return await catalog.CreatePageAsync(page, ct);
    }

    public async Task UpdatePageAsync(int id, StaticPageRequest request, CancellationToken ct = default)
    {
        var page = await catalog.GetPageByIdAsync(id, ct)
                   ?? throw new DomainException("Page not found.", 404);

        if (string.IsNullOrWhiteSpace(request.Title)) throw new DomainException("Page title is required.");

        var slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Title : request.Slug!);
        if (await catalog.PageSlugExistsAsync(slug, id, ct))
            throw new DomainException("A page with this slug already exists.", 409);

        var updated = new StaticPage
        {
            Id = id,
            Slug = slug,
            Title = request.Title.Trim(),
            BodyHtml = request.BodyHtml ?? string.Empty,
            IsPublished = request.IsPublished,
            UpdatedAt = DateTime.UtcNow
        };

        await catalog.UpdatePageAsync(updated, ct);
    }

    public async Task DeletePageAsync(int id, CancellationToken ct = default)
    {
        if (!await catalog.DeletePageAsync(id, ct)) throw new DomainException("Page not found.", 404);
    }

    // ---------------- Reviews ----------------

    public async Task<AdminReviewRow[]> ReviewsAsync(string? status, CancellationToken ct = default)
    {
        int? parsed = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ReviewStatus>(status, true, out var value))
            parsed = (int)value;

        var rows = await catalog.ListReviewsAsync(parsed, ct);
        return rows.Select(r => new AdminReviewRow(
            r.Id, r.ProductName, r.ProductSlug, r.CustomerName, r.Rating, r.Comment, r.CreatedAt,
            ((ReviewStatus)r.Status).ToString())).ToArray();
    }

    public async Task ModerateReviewAsync(int id, string status, int? actorId, CancellationToken ct = default)
    {
        if (!Enum.TryParse<ReviewStatus>(status, true, out var parsed))
            throw new DomainException("Status must be Approved, Rejected or Pending.");

        if (!await catalog.SetReviewStatusAsync(id, (int)parsed, ct))
            throw new DomainException("Review not found.", 404);

        await settings.AddAuditAsync(new AuditLog
        {
            UserId = actorId,
            Action = "review.moderate",
            Entity = "ProductReview",
            EntityId = id.ToString(),
            Details = parsed.ToString(),
            CreatedAt = DateTime.UtcNow
        }, ct);
    }

    // ---------------- Enquiries ----------------

    public async Task<AdminEnquiryRow[]> EnquiriesAsync(string? status, CancellationToken ct = default)
    {
        int? parsed = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<EnquiryStatus>(status, true, out var value))
            parsed = (int)value;

        var rows = await catalog.ListEnquiriesAsync(parsed, ct);
        return rows.Select(r => new AdminEnquiryRow(
            r.Id, r.Name, r.Phone, r.Email, r.Message, ((EnquiryStatus)r.Status).ToString(), r.CreatedAt)).ToArray();
    }

    public async Task UpdateEnquiryAsync(int id, string status, CancellationToken ct = default)
    {
        if (!Enum.TryParse<EnquiryStatus>(status, true, out var parsed))
            throw new DomainException("Status must be New, InProgress or Closed.");

        if (!await catalog.SetEnquiryStatusAsync(id, (int)parsed, ct))
            throw new DomainException("Enquiry not found.", 404);
    }
}
