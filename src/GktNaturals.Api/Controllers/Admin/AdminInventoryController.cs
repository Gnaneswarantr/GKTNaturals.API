namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/inventory")]
[Authorize]
public class AdminInventoryController(AdminInventoryBal inventory) : ControllerBase
{
    [HttpGet]
    [HasPermission("inventory.view")]
    public async Task<ActionResult> Get(
        [FromQuery] string? search,
        [FromQuery] bool? lowStock,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await inventory.GetAsync(search, lowStock, page, pageSize, ct);
        return Ok(new
        {
            summary = result.Summary,
            items = result.Items.Items,
            total = result.Items.Total,
            page = result.Items.Page,
            pageSize = result.Items.PageSize
        });
    }

    [HttpPost("adjust")]
    [HasPermission("inventory.manage")]
    public async Task<ActionResult<StockRowDto>> Adjust(StockAdjustRequest request, CancellationToken ct) =>
        Ok(await inventory.AdjustAsync(request, User.UserId(), ct));

    [HttpGet("history")]
    [HasPermission("inventory.view")]
    public async Task<ActionResult<StockMovementDto[]>> History(
        [FromQuery] int? variantId, [FromQuery] int take = 40, CancellationToken ct = default) =>
        Ok(await inventory.HistoryAsync(variantId, take, ct));
}
