namespace GktNaturals.Api.Controllers;

[ApiController]
[Route("api/account")]
[Authorize]
public class AccountController(AccountBal account) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> Dashboard(CancellationToken ct) =>
        Ok(await account.DashboardAsync(User.RequireUserId(), ct));

    [HttpGet("addresses")]
    public async Task<ActionResult<AddressDto[]>> Addresses(CancellationToken ct) =>
        Ok(await account.AddressesAsync(User.RequireUserId(), ct));

    [HttpPost("addresses")]
    public async Task<ActionResult<AddressDto>> CreateAddress(AddressRequest request, CancellationToken ct) =>
        Ok(await account.CreateAddressAsync(User.RequireUserId(), request, ct));

    [HttpPut("addresses/{id:int}")]
    public async Task<ActionResult<AddressDto>> UpdateAddress(int id, AddressRequest request, CancellationToken ct) =>
        Ok(await account.UpdateAddressAsync(User.RequireUserId(), id, request, ct));

    [HttpDelete("addresses/{id:int}")]
    public async Task<IActionResult> DeleteAddress(int id, CancellationToken ct)
    {
        await account.DeleteAddressAsync(User.RequireUserId(), id, ct);
        return NoContent();
    }

    [HttpGet("wishlist")]
    public async Task<ActionResult<WishlistItemDto[]>> Wishlist(CancellationToken ct) =>
        Ok(await account.WishlistAsync(User.RequireUserId(), ct));

    [HttpPost("wishlist/{productId:int}")]
    public async Task<IActionResult> AddWishlist(int productId, CancellationToken ct)
    {
        await account.AddWishlistAsync(User.RequireUserId(), productId, ct);
        return NoContent();
    }

    [HttpDelete("wishlist/{productId:int}")]
    public async Task<IActionResult> RemoveWishlist(int productId, CancellationToken ct)
    {
        await account.RemoveWishlistAsync(User.RequireUserId(), productId, ct);
        return NoContent();
    }
}
