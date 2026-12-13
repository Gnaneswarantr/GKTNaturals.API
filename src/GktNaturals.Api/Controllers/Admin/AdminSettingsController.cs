namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminSettingsController(AdminSettingsBal settings) : ControllerBase
{
    [HttpGet("settings")]
    [HasPermission("settings.view")]
    public async Task<ActionResult<SettingsDto>> Get(CancellationToken ct) =>
        Ok(await settings.GetAsync(ct));

    [HttpPut("settings")]
    [HasPermission("settings.manage")]
    public async Task<ActionResult<SettingsDto>> Update(SettingsDto request, CancellationToken ct) =>
        Ok(await settings.UpdateAsync(request, User.RequireUserId(), ct));

    [HttpGet("audit-logs")]
    [HasPermission("settings.view")]
    public async Task<ActionResult<Paginated<AuditLogDto>>> AuditLogs(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken ct = default) =>
        Ok(await settings.AuditLogsAsync(page, pageSize, ct));
}
