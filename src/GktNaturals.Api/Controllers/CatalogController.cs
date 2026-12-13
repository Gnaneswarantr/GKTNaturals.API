using Microsoft.AspNetCore.RateLimiting;

namespace GktNaturals.Api.Controllers;

[ApiController]
[Route("api/catalog")]
public class CatalogController(CatalogBal catalog) : ControllerBase
{
    [HttpGet("categories")]
    [AllowAnonymous]
    public async Task<ActionResult<CategoryDto[]>> Categories(CancellationToken ct) =>
        Ok(await catalog.CategoriesAsync(ct));

    [HttpGet("categories/{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<CategoryDto>> Category(string slug, CancellationToken ct) =>
        Ok(await catalog.CategoryAsync(slug, ct));

    [HttpGet("products")]
    [AllowAnonymous]
    public async Task<ActionResult<Paginated<ProductCardDto>>> Products(
        string? category,
        string? search,
        string? size,
        decimal? minPrice,
        decimal? maxPrice,
        bool? inStock,
        string? sort,
        int page = 1,
        int pageSize = 12,
        CancellationToken ct = default) =>
        Ok(await catalog.ProductsAsync(category, search, size, minPrice, maxPrice, inStock, sort, page, pageSize, ct));

    [HttpGet("products/{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<ProductDetailDto>> Product(string slug, CancellationToken ct) =>
        Ok(await catalog.ProductAsync(slug, User.UserId(), ct));

    [HttpGet("products/{id:int}/reviews")]
    [AllowAnonymous]
    public async Task<ActionResult<ReviewDto[]>> Reviews(int id, CancellationToken ct) =>
        Ok(await catalog.ReviewsAsync(id, ct));

    [HttpPost("products/{id:int}/reviews")]
    [Authorize]
    public async Task<IActionResult> SubmitReview(int id, ReviewRequest request, CancellationToken ct)
    {
        await catalog.SubmitReviewAsync(User.RequireUserId(), id, request, ct);
        return Ok(new { message = "Thank you! Your review will appear once approved." });
    }

    [HttpGet("combos")]
    [AllowAnonymous]
    public async Task<ActionResult<ComboDto[]>> Combos(CancellationToken ct) =>
        Ok(await catalog.CombosAsync(ct));

    [HttpGet("banners")]
    [AllowAnonymous]
    public async Task<ActionResult<BannerDto[]>> Banners(CancellationToken ct) =>
        Ok(await catalog.BannersAsync(ct));

    [HttpGet("pages/{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<StaticPageDto>> Page(string slug, CancellationToken ct) =>
        Ok(await catalog.PageAsync(slug, ct));

    [HttpGet("store")]
    [AllowAnonymous]
    public async Task<ActionResult<SettingsDto>> StoreInfo(CancellationToken ct) =>
        Ok(await catalog.StoreInfoAsync(ct));

    [HttpGet("serviceability/{pincode}")]
    [AllowAnonymous]
    public async Task<ActionResult<ServiceabilityDto>> Serviceability(string pincode, CancellationToken ct) =>
        Ok(await catalog.ServiceabilityAsync(pincode, ct));

    [HttpPost("contact")]
    [AllowAnonymous]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Contact(EnquiryRequest request, CancellationToken ct)
    {
        await catalog.ContactAsync(request, ct);
        return Ok(new { message = "Thank you! Our team will get back to you within one working day." });
    }
}
