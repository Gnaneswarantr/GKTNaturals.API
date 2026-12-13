namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/delivery")]
[Authorize]
public class AdminDeliveryController(AdminDeliveryBal delivery) : ControllerBase
{
    [HttpGet("zones")]
    [HasPermission("delivery.view")]
    public async Task<ActionResult<DeliveryZoneDto[]>> Zones(CancellationToken ct) =>
        Ok(await delivery.ZonesAsync(ct));

    [HttpPost("zones")]
    [HasPermission("delivery.manage")]
    public async Task<ActionResult> CreateZone(DeliveryZoneRequest request, CancellationToken ct) =>
        Ok(new { id = await delivery.CreateZoneAsync(request, ct) });

    [HttpPut("zones/{id:int}")]
    [HasPermission("delivery.manage")]
    public async Task<IActionResult> UpdateZone(int id, DeliveryZoneRequest request, CancellationToken ct)
    {
        await delivery.UpdateZoneAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("zones/{id:int}")]
    [HasPermission("delivery.manage")]
    public async Task<IActionResult> DeleteZone(int id, CancellationToken ct)
    {
        await delivery.DeleteZoneAsync(id, ct);
        return NoContent();
    }

    [HttpGet("dispatch")]
    [HasPermission("delivery.view")]
    public async Task<ActionResult<DispatchItemDto[]>> Dispatch(CancellationToken ct) =>
        Ok(await delivery.DispatchAsync(ct));

    [HttpPost("dispatch/assign")]
    [HasPermission("delivery.manage")]
    public async Task<IActionResult> Assign(DispatchAssignRequest request, CancellationToken ct)
    {
        await delivery.AssignAsync(request, User.UserId(), ct);
        return NoContent();
    }
}
