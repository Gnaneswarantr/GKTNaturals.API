using GktNaturals.Api.BAL.Common;

namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/orders")]
[Authorize]
public class AdminOrdersController(OrderBal orders) : ControllerBase
{
    [HttpGet]
    [HasPermission("orders.view")]
    public async Task<ActionResult<Paginated<AdminOrderListItem>>> List(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? paymentStatus,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await orders.AdminListAsync(search, status, paymentStatus, from, to, page, pageSize, ct));

    [HttpGet("{id:int}")]
    [HasPermission("orders.view")]
    public async Task<ActionResult<AdminOrderDetail>> Detail(int id, CancellationToken ct) =>
        Ok(await orders.AdminDetailAsync(id, ct));

    [HttpPost("{id:int}/status")]
    [HasPermission("orders.manage")]
    public async Task<ActionResult<OrderDetailDto>> ChangeStatus(
        int id, OrderStatusRequest request, CancellationToken ct) =>
        Ok(await orders.ChangeStatusAsync(id, request, User.RequireUserId(), ct));

    [HttpPost("{id:int}/cancel")]
    [HasPermission("orders.manage")]
    public async Task<ActionResult<OrderDetailDto>> Cancel(
        int id, [FromBody] CancelOrderRequest? request, CancellationToken ct) =>
        Ok(await orders.CancelAsync(id, null, request?.Reason ?? "Cancelled by staff",
            User.RequireUserId(), true, ct));

    [HttpGet("{id:int}/invoice")]
    [HasPermission("orders.view")]
    public async Task<IActionResult> Invoice(int id, CancellationToken ct) =>
        Content(await orders.InvoiceHtmlAsync(id, null, ct), "text/html");
}
