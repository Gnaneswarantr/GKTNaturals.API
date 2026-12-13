namespace GktNaturals.Api.Controllers;

[ApiController]
[Route("api/cart")]
public class CartController(CartBal carts) : ControllerBase
{
    private string? CartKey => Request.Headers["X-Cart-Key"].FirstOrDefault();
    private int? UserId => User.UserId();

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> Get([FromQuery] string? pincode, CancellationToken ct) =>
        Ok(await carts.GetAsync(UserId, CartKey, pincode, ct));

    [HttpPost("items")]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> AddItem(
        AddCartItemRequest request, [FromQuery] string? pincode, CancellationToken ct) =>
        Ok(await carts.AddItemAsync(UserId, CartKey, request, pincode, ct));

    [HttpPut("items/{itemId:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> UpdateItem(
        int itemId, UpdateCartItemRequest request, [FromQuery] string? pincode, CancellationToken ct) =>
        Ok(await carts.UpdateItemAsync(UserId, CartKey, itemId, request.Quantity, pincode, ct));

    [HttpDelete("items/{itemId:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> RemoveItem(
        int itemId, [FromQuery] string? pincode, CancellationToken ct) =>
        Ok(await carts.RemoveItemAsync(UserId, CartKey, itemId, pincode, ct));

    [HttpPost("coupon")]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> ApplyCoupon(
        ApplyCouponRequest request, [FromQuery] string? pincode, CancellationToken ct)
    {
        try
        {
            return Ok(await carts.ApplyCouponAsync(UserId, CartKey, request.Code, pincode, ct));
        }
        catch (CouponRejectedException ex)
        {
            return BadRequest(new { message = ex.Message, cart = ex.Cart });
        }
    }
}
