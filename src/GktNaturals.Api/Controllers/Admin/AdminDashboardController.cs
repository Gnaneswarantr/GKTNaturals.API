namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/dashboard")]
[Authorize]
[HasPermission("dashboard.view")]
public class AdminDashboardController(AdminReportBal reports) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminDashboardDto>> Get(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct) =>
        Ok(await reports.DashboardAsync(from, to, ct));
}
