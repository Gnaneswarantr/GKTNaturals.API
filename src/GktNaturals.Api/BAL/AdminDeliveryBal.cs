using System.Text.RegularExpressions;
using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class AdminDeliveryBal(ICatalogRepository catalog, IOrderRepository orders)
{
    public async Task<DeliveryZoneDto[]> ZonesAsync(CancellationToken ct = default)
    {
        var zones = await catalog.GetZonesAsync(ct);
        return zones.Select(ToDto).ToArray();
    }

    public async Task<int> CreateZoneAsync(DeliveryZoneRequest request, CancellationToken ct = default)
    {
        var error = await ValidateZoneAsync(request, null, ct);
        if (error is not null) throw new DomainException(error);

        var zone = new DeliveryZone
        {
            Name = request.Name.Trim(),
            DeliveryFee = request.DeliveryFee,
            FreeDeliveryThreshold = request.FreeDeliveryThreshold,
            EstimatedDays = request.EstimatedDays,
            IsActive = request.IsActive,
            Pincodes = request.Pincodes.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).Distinct().ToArray()
        };

        return await catalog.CreateZoneAsync(zone, ct);
    }

    public async Task UpdateZoneAsync(int id, DeliveryZoneRequest request, CancellationToken ct = default)
    {
        _ = await catalog.GetZoneByIdAsync(id, ct)
            ?? throw new DomainException("Delivery zone not found.", 404);

        var error = await ValidateZoneAsync(request, id, ct);
        if (error is not null) throw new DomainException(error);

        var zone = new DeliveryZone
        {
            Id = id,
            Name = request.Name.Trim(),
            DeliveryFee = request.DeliveryFee,
            FreeDeliveryThreshold = request.FreeDeliveryThreshold,
            EstimatedDays = request.EstimatedDays,
            IsActive = request.IsActive,
            Pincodes = request.Pincodes.Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim()).Distinct().ToArray()
        };

        await catalog.UpdateZoneAsync(zone, ct);
    }

    public async Task DeleteZoneAsync(int id, CancellationToken ct = default)
    {
        _ = await catalog.GetZoneByIdAsync(id, ct) ?? throw new DomainException("Delivery zone not found.", 404);
        await catalog.DeleteZoneAsync(id, ct);
    }

    public async Task<DispatchItemDto[]> DispatchAsync(CancellationToken ct = default)
    {
        var rows = await orders.GetDispatchAsync(ct);

        return rows.Select(r => new DispatchItemDto(
            r.OrderId,
            r.OrderNumber,
            r.CustomerName,
            r.Pincode,
            ((OrderStatus)r.OrderStatus).ToString(),
            r.PlacedAt,
            r.GrandTotal,
            r.DeliveryId,
            r.AssigneeName,
            r.TrackingReference,
            ((DeliveryStatus)(r.DeliveryStatus ?? (int)DeliveryStatus.Pending)).ToString())).ToArray();
    }

    public async Task AssignAsync(DispatchAssignRequest request, int? actorId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(request.OrderId, ct)
                    ?? throw new DomainException("Order not found.", 404);

        if (!Enum.TryParse<DeliveryStatus>(request.DeliveryStatus, true, out var status))
            throw new DomainException("Choose a valid delivery status.");

        await orders.UpsertDeliveryAsync(order.Id, status, request.AssigneeName, request.AssigneePhone,
            request.TrackingReference, ct);

        if (status == DeliveryStatus.Delivered && order.Status == OrderStatus.OutForDelivery)
        {
            await orders.ChangeStatusAsync(order.Id, OrderStatus.Delivered, "Delivered (delivery update)", actorId,
                true, order.PaymentMethod == PaymentMethod.Cod, ct);
        }
    }

    private async Task<string?> ValidateZoneAsync(DeliveryZoneRequest request, int? zoneId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return "Zone name is required.";
        if (request.DeliveryFee < 0) return "Delivery fee cannot be negative.";
        if (request.FreeDeliveryThreshold < 0) return "Free delivery threshold cannot be negative.";
        if (request.EstimatedDays <= 0) return "Estimated days must be at least 1.";

        var pincodes = request.Pincodes.Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim()).Distinct().ToArray();
        if (pincodes.Length == 0) return "Add at least one serviceable PIN code.";
        if (pincodes.Any(p => !Regex.IsMatch(p, @"^\d{6}$"))) return "PIN codes must be 6 digits.";

        var conflicting = await catalog.GetConflictingPincodesAsync(pincodes, zoneId, ct);
        return conflicting.Count == 0
            ? null
            : $"PIN code(s) already in another zone: {string.Join(", ", conflicting)}.";
    }

    private static DeliveryZoneDto ToDto(ZoneRow zone) => new(
        zone.Id, zone.Name, zone.DeliveryFee, zone.FreeDeliveryThreshold, zone.EstimatedDays, zone.IsActive,
        string.IsNullOrWhiteSpace(zone.Pincodes)
            ? []
            : zone.Pincodes.Split(',', StringSplitOptions.RemoveEmptyEntries));
}
