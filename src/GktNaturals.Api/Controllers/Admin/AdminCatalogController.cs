namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminCatalogController(AdminCatalogBal catalog) : ControllerBase
{
    [HttpGet("categories")]
    [HasPermission("catalog.view")]
    public async Task<ActionResult<CategoryDto[]>> Categories(CancellationToken ct) =>
        Ok(await catalog.CategoriesAsync(ct));

    [HttpPost("categories")]
    [HasPermission("catalog.manage")]
    public async Task<ActionResult<CategoryDto>> CreateCategory(CategoryRequest request, CancellationToken ct) =>
        Ok(await catalog.CreateCategoryAsync(request, ct));

    [HttpPut("categories/{id:int}")]
    [HasPermission("catalog.manage")]
    public async Task<ActionResult<CategoryDto>> UpdateCategory(
        int id, CategoryRequest request, CancellationToken ct) =>
        Ok(await catalog.UpdateCategoryAsync(id, request, ct));

    [HttpDelete("categories/{id:int}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> DeactivateCategory(int id, CancellationToken ct)
    {
        await catalog.DeactivateCategoryAsync(id, ct);
        return NoContent();
    }

    [HttpGet("products")]
    [HasPermission("catalog.view")]
    public async Task<ActionResult<Paginated<AdminProductRowDto>>> Products(
        [FromQuery] string? search,
        [FromQuery] int? categoryId,
        [FromQuery] bool? active,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default) =>
        Ok(await catalog.ProductsAsync(search, categoryId, active, page, pageSize, ct));

    [HttpGet("products/{id:int}")]
    [HasPermission("catalog.view")]
    public async Task<ActionResult<AdminProductDto>> Product(int id, CancellationToken ct) =>
        Ok(await catalog.ProductAsync(id, ct));

    [HttpPost("products")]
    [HasPermission("catalog.manage")]
    public async Task<ActionResult<AdminProductDto>> CreateProduct(ProductRequest request, CancellationToken ct) =>
        Ok(await catalog.CreateProductAsync(request, User.UserId(), ct));

    [HttpPut("products/{id:int}")]
    [HasPermission("catalog.manage")]
    public async Task<ActionResult<AdminProductDto>> UpdateProduct(
        int id, ProductRequest request, CancellationToken ct) =>
        Ok(await catalog.UpdateProductAsync(id, request, User.UserId(), ct));

    [HttpDelete("products/{id:int}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> DeactivateProduct(int id, CancellationToken ct)
    {
        await catalog.DeactivateProductAsync(id, ct);
        return NoContent();
    }
}
