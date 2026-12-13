namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/customers")]
[Authorize]
public class AdminCustomersController(AdminCustomerBal customers) : ControllerBase
{
    [HttpGet]
    [HasPermission("customers.view")]
    public async Task<ActionResult<Paginated<CustomerListItemDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await customers.ListAsync(search, page, pageSize, ct));

    [HttpGet("{id:int}")]
    [HasPermission("customers.view")]
    public async Task<ActionResult<CustomerDetailDto>> Detail(int id, CancellationToken ct) =>
        Ok(await customers.DetailAsync(id, ct));

    [HttpPut("{id:int}/status")]
    [HasPermission("customers.manage")]
    public async Task<IActionResult> UpdateStatus(
        int id, CustomerStatusRequest request, CancellationToken ct)
    {
        await customers.UpdateStatusAsync(id, request, User.RequireUserId(), ct);
        return NoContent();
    }
}
