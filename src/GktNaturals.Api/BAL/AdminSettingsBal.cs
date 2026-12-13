using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class AdminSettingsBal(SettingsBal settings, ISettingsRepository repository)
{
    public async Task<SettingsDto> GetAsync(CancellationToken ct = default) =>
        new(await settings.GetAllAsync(ct));

    public async Task<SettingsDto> UpdateAsync(SettingsDto request, int actorId, CancellationToken ct = default)
    {
        if (request.Values.TryGetValue("TaxPercent", out var taxRaw))
        {
            if (!decimal.TryParse(taxRaw, out var tax) || tax < 0 || tax > 100)
                throw new DomainException("Tax percent must be between 0 and 100.");
        }

        if (request.Values.TryGetValue("FreeDeliveryThreshold", out var thresholdRaw))
        {
            if (!decimal.TryParse(thresholdRaw, out var threshold) || threshold < 0)
                throw new DomainException("Free delivery threshold cannot be negative.");
        }

        if (request.Values.TryGetValue("DefaultDeliveryFee", out var feeRaw))
        {
            if (!decimal.TryParse(feeRaw, out var fee) || fee < 0)
                throw new DomainException("Delivery fee cannot be negative.");
        }

        var updated = await settings.SaveAsync(request.Values, ct);

        await repository.AddAuditAsync(new AuditLog
        {
            UserId = actorId,
            Action = "settings.update",
            Entity = "StoreSetting",
            Details = string.Join(", ", request.Values.Keys),
            CreatedAt = DateTime.UtcNow
        }, ct);

        return new SettingsDto(updated);
    }

    public async Task<Paginated<AuditLogDto>> AuditLogsAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var rows = await repository.ListAuditAsync(page, pageSize, ct);
        var items = rows.Items.Select(a => new AuditLogDto(
            a.Id, a.UserName, a.Action, a.Entity, a.EntityId, a.Details, a.CreatedAt)).ToArray();

        return new Paginated<AuditLogDto>(items, rows.Total, page, pageSize);
    }
}
