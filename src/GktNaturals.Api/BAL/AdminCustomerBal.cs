using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class AdminCustomerBal(IUserRepository users, IOrderRepository orders, ISettingsRepository settings)
{
    public async Task<Paginated<CustomerListItemDto>> ListAsync(
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var rows = await users.ListCustomersAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            page, pageSize, ct);

        var items = rows.Items.Select(r => new CustomerListItemDto(
            r.Id, r.FullName, r.Mobile, r.Email, r.CreatedAt, r.IsActive, r.OrderCount, r.TotalSpent)).ToArray();

        return new Paginated<CustomerListItemDto>(items, rows.Total, page, pageSize);
    }

    public async Task<CustomerDetailDto> DetailAsync(int id, CancellationToken ct = default)
    {
        var customer = await users.GetCustomerAsync(id, ct)
                       ?? throw new DomainException("Customer not found.", 404);

        var addresses = await users.GetAddressesAsync(id, ct);
        var recent = await orders.ListForUserAsync(id, null, 1, 20, ct);

        return new CustomerDetailDto(
            customer.Id,
            customer.FullName,
            customer.Mobile,
            customer.Email,
            customer.CreatedAt,
            customer.IsActive,
            customer.Role,
            customer.InternalNotes,
            addresses.Select(a => a.ToDto()).ToArray(),
            recent.Items.Select(o => o.ToSummary()).ToArray(),
            customer.TotalOrders,
            customer.TotalSpent);
    }

    public async Task UpdateStatusAsync(
        int id, CustomerStatusRequest request, int actorId, CancellationToken ct = default)
    {
        _ = await users.GetByIdAsync(id, ct) ?? throw new DomainException("Customer not found.", 404);

        if (id == actorId) throw new DomainException("You cannot change your own account status.");

        await users.UpdateCustomerStatusAsync(id, request.IsActive, request.InternalNotes?.Trim(), ct);

        await settings.AddAuditAsync(new AuditLog
        {
            UserId = actorId,
            Action = request.IsActive ? "customer.activate" : "customer.deactivate",
            Entity = "User",
            EntityId = id.ToString(),
            Details = request.InternalNotes,
            CreatedAt = DateTime.UtcNow
        }, ct);
    }
}
