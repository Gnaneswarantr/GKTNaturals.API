namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/reports")]
[Authorize]
[HasPermission("reports.view")]
public class AdminReportsController(AdminReportBal reports, OrderBal orders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ReportDto>> Get(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct) =>
        Ok(await reports.ReportAsync(from, to, ct));

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var (content, fileName) = await orders.ExportCsvAsync(from, to, ct);
        return File(content, "text/csv", fileName);
    }
}
