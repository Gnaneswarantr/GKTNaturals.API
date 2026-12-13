namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminUsersController(AdminUserBal users) : ControllerBase
{
    [HttpGet("users")]
    [HasPermission("users.view")]
    public async Task<ActionResult<AdminUserDto[]>> Users(CancellationToken ct) =>
        Ok(await users.UsersAsync(ct));

    [HttpPost("users")]
    [HasPermission("users.manage")]
    public async Task<ActionResult> CreateUser(AdminUserRequest request, CancellationToken ct) =>
        Ok(new { id = await users.CreateUserAsync(request, User.RequireUserId(), ct) });

    [HttpPut("users/{id:int}")]
    [HasPermission("users.manage")]
    public async Task<IActionResult> UpdateUser(int id, AdminUserRequest request, CancellationToken ct)
    {
        await users.UpdateUserAsync(id, request, User.RequireUserId(), ct);
        return NoContent();
    }

    [HttpDelete("users/{id:int}")]
    [HasPermission("users.manage")]
    public async Task<IActionResult> DeactivateUser(int id, CancellationToken ct)
    {
        await users.DeactivateUserAsync(id, User.RequireUserId(), ct);
        return NoContent();
    }

    [HttpGet("roles")]
    [HasPermission("users.view")]
    public async Task<ActionResult<RoleDto[]>> Roles(CancellationToken ct) =>
        Ok(await users.RolesAsync(ct));

    [HttpPost("roles")]
    [HasPermission("users.manage")]
    public async Task<ActionResult> CreateRole(RoleRequest request, CancellationToken ct) =>
        Ok(new { id = await users.CreateRoleAsync(request, ct) });

    [HttpPut("roles/{id:int}")]
    [HasPermission("users.manage")]
    public async Task<IActionResult> UpdateRole(int id, RoleRequest request, CancellationToken ct)
    {
        await users.UpdateRoleAsync(id, request, User.RequireUserId(), ct);
        return NoContent();
    }

    [HttpGet("permissions")]
    [HasPermission("users.view")]
    public async Task<ActionResult<PermissionDto[]>> Permissions(CancellationToken ct) =>
        Ok(await users.PermissionsAsync(ct));
}
