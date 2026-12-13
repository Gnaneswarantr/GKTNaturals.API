using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GktNaturals.Api.Infrastructure;

/// <summary>Enforces a module permission claim on admin endpoints. Admin role bypasses individual checks.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class HasPermissionAttribute(string permission) : Attribute, IAsyncAuthorizationFilter
{
    public string Permission { get; } = permission;

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Authentication required." });
            return Task.CompletedTask;
        }

        if (!user.HasPermission(Permission))
        {
            context.Result = new ObjectResult(new { message = $"Missing permission: {Permission}" }) { StatusCode = 403 };
            return Task.CompletedTask;
        }

        return Task.CompletedTask;
    }
}
