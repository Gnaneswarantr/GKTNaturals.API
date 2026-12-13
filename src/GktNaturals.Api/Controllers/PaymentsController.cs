using System.Text.Json;

namespace GktNaturals.Api.Controllers;

[ApiController]
[Route("api/payments")]
public class PaymentsController(PaymentBal payments) : ControllerBase
{
    [HttpPost("orders/{orderId:int}/upi")]
    [Authorize]
    public async Task<ActionResult<PaymentInitiationDto>> InitiateUpi(int orderId, CancellationToken ct) =>
        Ok(await payments.InitiateUpiAsync(User.RequireUserId(), orderId, ct));

    [HttpGet("orders/{orderId:int}")]
    [Authorize]
    public async Task<ActionResult<PaymentDto[]>> ForOrder(int orderId, CancellationToken ct)
    {
        var isAdmin = User.IsInRole("Admin") || User.HasPermission("orders.view");
        return Ok(await payments.ForOrderAsync(User.RequireUserId(), isAdmin, orderId, ct));
    }

    /// <summary>Gateway callback. The browser redirect is never trusted; only a signed callback settles a payment.</summary>
    [HttpPost("webhook/upi")]
    [AllowAnonymous]
    public async Task<IActionResult> UpiWebhook([FromBody] JsonElement body, CancellationToken ct)
    {
        var gatewayOrderId = body.TryGetProperty("gatewayOrderId", out var goid) ? goid.GetString() : null;
        var gatewayPaymentId = body.TryGetProperty("gatewayPaymentId", out var gpid) ? gpid.GetString() : null;
        var status = body.TryGetProperty("status", out var st) ? st.GetString() : null;

        var result = await payments.HandleCallbackAsync(
            body.GetRawText(),
            Request.Headers["X-Upi-Signature"].FirstOrDefault(),
            gatewayOrderId,
            gatewayPaymentId,
            status,
            ct);

        return Ok(new { status = result.Status });
    }

    /// <summary>Development-only helper that signs a callback exactly like the gateway would.</summary>
    [HttpPost("upi/simulate")]
    [Authorize]
    public async Task<IActionResult> SimulateUpi(
        [FromQuery] string gatewayOrderId, [FromQuery] string outcome = "success", CancellationToken ct = default)
    {
        var (status, orderId) = await payments.SimulateAsync(User.RequireUserId(), gatewayOrderId, outcome, ct);
        return Ok(new { status, orderId });
    }

    [HttpGet("options")]
    [AllowAnonymous]
    public async Task<ActionResult<SettingsDto>> GatewayOptions(CancellationToken ct) =>
        Ok(await payments.OptionsAsync(ct));
}
