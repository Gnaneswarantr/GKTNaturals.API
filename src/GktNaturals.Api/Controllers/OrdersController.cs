namespace GktNaturals.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController(OrderBal orders) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<OrderDetailDto>> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var userId = User.RequireUserId();

        var idempotencyKey = request.IdempotencyKey;
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        }

        var cartKey = Request.Headers["X-Cart-Key"].FirstOrDefault();

        var order = await orders.CreateAsync(
            userId,
            userId,
            cartKey,
            request.AddressId,
            request.NewAddress,
            request.PaymentMethod,
            request.CouponCode,
            request.Notes,
            idempotencyKey,
            ct);

        return Ok(order);
    }

    [HttpGet]
    public async Task<ActionResult<Paginated<OrderSummaryDto>>> List(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default) =>
        Ok(await orders.ListAsync(User.RequireUserId(), status, page, pageSize, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDetailDto>> Detail(int id, CancellationToken ct) =>
        Ok(await orders.DetailAsync(User.RequireUserId(), id, ct));

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<OrderDetailDto>> Cancel(
        int id, [FromBody] CancelOrderRequest? request, CancellationToken ct)
    {
        var userId = User.RequireUserId();
        return Ok(await orders.CancelAsync(id, userId, request?.Reason ?? "Cancelled by customer", userId, false, ct));
    }

    [HttpGet("{id:int}/invoice")]
    public async Task<IActionResult> Invoice(int id, CancellationToken ct) =>
        Content(await orders.InvoiceHtmlAsync(id, User.RequireUserId(), ct), "text/html");
}

public record CancelOrderRequest(string? Reason);
