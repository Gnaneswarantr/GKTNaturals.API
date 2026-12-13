namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminOffersController(AdminOfferBal offers) : ControllerBase
{
    [HttpGet("coupons")]
    [HasPermission("offers.view")]
    public async Task<ActionResult<CouponDto[]>> Coupons(CancellationToken ct) =>
        Ok(await offers.CouponsAsync(ct));

    [HttpPost("coupons")]
    [HasPermission("offers.manage")]
    public async Task<ActionResult<CouponDto>> CreateCoupon(CouponRequest request, CancellationToken ct) =>
        Ok(await offers.CreateCouponAsync(request, ct));

    [HttpPut("coupons/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<ActionResult<CouponDto>> UpdateCoupon(
        int id, CouponRequest request, CancellationToken ct) =>
        Ok(await offers.UpdateCouponAsync(id, request, ct));

    [HttpDelete("coupons/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> DeactivateCoupon(int id, CancellationToken ct)
    {
        await offers.DeactivateCouponAsync(id, ct);
        return NoContent();
    }

    [HttpGet("combos")]
    [HasPermission("offers.view")]
    public async Task<ActionResult<ComboDto[]>> Combos(CancellationToken ct) =>
        Ok(await offers.CombosAsync(ct));

    [HttpPost("combos")]
    [HasPermission("offers.manage")]
    public async Task<ActionResult> CreateCombo(ComboRequest request, CancellationToken ct) =>
        Ok(new { id = await offers.CreateComboAsync(request, ct) });

    [HttpPut("combos/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> UpdateCombo(int id, ComboRequest request, CancellationToken ct)
    {
        await offers.UpdateComboAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("combos/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> DeactivateCombo(int id, CancellationToken ct)
    {
        await offers.DeactivateComboAsync(id, ct);
        return NoContent();
    }
}
