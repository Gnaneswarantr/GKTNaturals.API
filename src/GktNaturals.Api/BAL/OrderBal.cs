using System.Text;
using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;
using GktNaturals.Api.Infrastructure;

namespace GktNaturals.Api.BAL;

public class OrderBal(
    IOrderRepository orders,
    ICartRepository carts,
    IUserRepository users,
    ICatalogRepository catalog,
    SettingsBal settings,
    PricingBal pricing,
    CartBal cartBal,
    ISettingsRepository auditRepository)
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedTransitions = new()
    {
        [OrderStatus.Placed] = [OrderStatus.Confirmed, OrderStatus.Cancelled],
        [OrderStatus.Confirmed] = [OrderStatus.Packed, OrderStatus.Cancelled],
        [OrderStatus.Packed] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        [OrderStatus.Shipped] = [OrderStatus.OutForDelivery],
        [OrderStatus.OutForDelivery] = [OrderStatus.Delivered, OrderStatus.Returned],
        [OrderStatus.Delivered] = [OrderStatus.Returned],
        [OrderStatus.Cancelled] = [],
        [OrderStatus.Returned] = []
    };

    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        AllowedTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

    public static OrderStatus ParseStatus(string value) =>
        Enum.TryParse<OrderStatus>(value, true, out var status)
            ? status
            : throw new DomainException($"Unknown order status '{value}'.");

    public async Task<OrderDetailDto> CreateAsync(
        int userId,
        int? cartOwnerId,
        string? cartKey,
        int? addressId,
        AddressRequest? newAddress,
        string paymentMethodRaw,
        string? couponCode,
        string? notes,
        string? idempotencyKey,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await orders.GetByIdempotencyKeyAsync(userId, idempotencyKey, ct);
            if (existing is not null) return existing.ToDetail();
        }

        var cart = await cartBal.GetOrCreateAsync(cartOwnerId, cartKey, ct);
        var cartLines = await carts.GetLinesAsync(cart.Id, ct);
        if (cartLines.Count == 0) throw new DomainException("Your cart is empty.");

        CustomerAddress? address;
        if (addressId.HasValue)
        {
            address = await users.GetAddressAsync(addressId.Value, userId, ct)
                      ?? throw new DomainException("Address not found.", 404);
        }
        else if (newAddress is not null)
        {
            AccountBal.ValidateAddress(newAddress);
            address = new CustomerAddress
            {
                UserId = userId,
                RecipientName = newAddress.RecipientName.Trim(),
                Phone = newAddress.Phone.Trim(),
                Line1 = newAddress.Line1.Trim(),
                Line2 = newAddress.Line2?.Trim(),
                Landmark = newAddress.Landmark?.Trim(),
                City = newAddress.City.Trim(),
                State = newAddress.State.Trim(),
                Pincode = newAddress.Pincode.Trim(),
                IsDefault = newAddress.IsDefault,
                CreatedAt = DateTime.UtcNow
            };
            address.Id = await users.CreateAddressAsync(address, ct);
        }
        else
        {
            throw new DomainException("A delivery address is required.");
        }

        if (!Enum.TryParse<PaymentMethod>(paymentMethodRaw, true, out var method))
            throw new DomainException("Select UPI, Cash on Delivery or WhatsApp.");

        var config = await settings.GetAllAsync(ct);
        var quote = await pricing.QuoteAsync(cart.Id, address.Pincode, couponCode, userId, ct);

        if (quote.Lines.Count == 0) throw new DomainException("Your cart is empty.");
        var blocked = quote.Lines.FirstOrDefault(l => l.Note is not null);
        if (blocked is not null) throw new DomainException($"{blocked.ProductName}: {blocked.Note}");

        var zone = await pricing.ResolveZoneAsync(address.Pincode, ct);
        if (zone is null) throw new DomainException($"We do not deliver to PIN code {address.Pincode} yet.");

        if (quote.CouponMessage is not null && !string.IsNullOrWhiteSpace(couponCode))
            throw new DomainException(quote.CouponMessage);

        if (method == PaymentMethod.Cod)
        {
            if (!SettingsBal.ParseBool(config.GetValueOrDefault("CodEnabled"), true))
                throw new DomainException("Cash on Delivery is currently unavailable.");

            var max = SettingsBal.ParseDecimal(config.GetValueOrDefault("CodMaxAmount"), 10000m);
            if (quote.GrandTotal > max)
                throw new DomainException($"Cash on Delivery is available up to ₹{max:0}. Please pay online.");
        }
        else if (method == PaymentMethod.Upi && !SettingsBal.ParseBool(config.GetValueOrDefault("UpiEnabled"), true))
        {
            throw new DomainException("UPI payments are currently unavailable.");
        }

        var coupon = quote.CouponCode is null ? null : await catalog.GetCouponByCodeAsync(quote.CouponCode, ct);

        var comboIds = quote.Lines.Where(l => l.ComboId.HasValue).Select(l => l.ComboId!.Value).Distinct().ToArray();
        var components = await catalog.GetComboItemsAsync(comboIds, ct);

        var stockChanges = new List<StockChange>();
        foreach (var line in quote.Lines)
        {
            if (line.VariantId is int variantId)
            {
                stockChanges.Add(new StockChange(variantId, line.Quantity));
            }
            else if (line.ComboId is int comboId)
            {
                stockChanges.AddRange(components
                    .Where(c => c.ComboId == comboId)
                    .Select(c => new StockChange(c.ProductVariantId, c.Quantity * line.Quantity)));
            }
        }

        var now = DateTime.UtcNow;
        var draft = new NewOrder(
            userId,
            cart.Id,
            (int)method,
            quote.SubTotal,
            quote.DiscountTotal,
            quote.DeliveryFee,
            quote.TaxTotal,
            Money.Round(quote.SubTotal - quote.DiscountTotal + quote.DeliveryFee + quote.TaxTotal),
            coupon?.Id,
            quote.CouponCode,
            string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
            notes,
            address.RecipientName,
            address.Phone,
            address.Line1,
            address.Line2,
            address.Landmark,
            address.City,
            address.State,
            address.Pincode,
            method == PaymentMethod.Upi ? $"upi_{Guid.NewGuid():N}" : null,
            now,
            quote.Lines.Select(l => new NewOrderLine(l.VariantId, l.ComboId, l.ProductName, l.VariantSize, l.Sku,
                l.UnitPrice, l.Quantity, l.LineTotal, l.ComboComponents, l.ImageUrl)).ToList(),
            stockChanges);

        int orderId;
        try
        {
            orderId = await orders.CreateAsync(draft, ct);
        }
        catch (StockConflictException)
        {
            throw new DomainException("One or more items just went out of stock. Please review your cart.");
        }

        var created = await orders.GetByIdAsync(orderId, ct)
                      ?? throw new DomainException("Order could not be loaded.", 500);

        if (method == PaymentMethod.WhatsApp)
        {
            await auditRepository.AddAuditAsync(new AuditLog
            {
                UserId = userId,
                Action = "order.whatsapp",
                Entity = "SalesOrder",
                EntityId = created.Id.ToString(),
                Details = $"Order {created.OrderNumber} placed via WhatsApp.",
                CreatedAt = DateTime.UtcNow
            }, ct);
        }

        return created.ToDetail();
    }

    public async Task<Paginated<OrderSummaryDto>> ListAsync(
        int userId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        OrderStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(status, true, out var value))
        {
            parsed = value;
        }

        var rows = await orders.ListForUserAsync(userId, parsed, page, pageSize, ct);
        return new Paginated<OrderSummaryDto>(rows.Items.Select(o => o.ToSummary()).ToArray(), rows.Total, page, pageSize);
    }

    public async Task<OrderDetailDto> DetailAsync(int userId, int orderId, CancellationToken ct = default)
    {
        var order = await orders.GetForUserAsync(userId, orderId, ct)
                    ?? throw new DomainException("Order not found.", 404);
        return order.ToDetail();
    }

    public async Task<OrderDetailDto> CancelAsync(
        int orderId, int? ownerUserId, string? reason, int actorId, bool isAdmin, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct)
                    ?? throw new DomainException("Order not found.", 404);

        if (!isAdmin && order.UserId != ownerUserId) throw new DomainException("Order not found.", 404);

        if (order.Status is OrderStatus.Cancelled or OrderStatus.Returned)
            throw new DomainException("This order is already closed.");

        if (order.Status is not (OrderStatus.Placed or OrderStatus.Confirmed or OrderStatus.Packed))
            throw new DomainException("Orders can only be cancelled before dispatch. Please contact support for returns.");

        var changes = new List<StockChange>();
        foreach (var item in order.Items)
        {
            if (item.ProductVariantId is int variantId)
            {
                changes.Add(new StockChange(variantId, item.Quantity));
            }
            else if (item.ComboId is int comboId)
            {
                var components = await catalog.GetComboItemsAsync([comboId], ct);
                changes.AddRange(components.Select(c => new StockChange(c.ProductVariantId, c.Quantity * item.Quantity)));
            }
        }

        await orders.RestockAsync(changes, order.OrderNumber, actorId, ct);
        await orders.SetCancelledAsync(orderId,
            string.IsNullOrWhiteSpace(reason) ? "Cancelled" : reason!.Trim(),
            order.PaymentStatus == PaymentStatus.Paid, ct);

        return (await orders.GetByIdAsync(orderId, ct))!.ToDetail();
    }

    public async Task<OrderDetailDto> ChangeStatusAsync(
        int orderId, OrderStatusRequest request, int actorId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct)
                    ?? throw new DomainException("Order not found.", 404);

        var target = ParseStatus(request.Status);
        if (!CanTransition(order.Status, target))
            throw new DomainException($"Cannot move an order from {order.Status} to {target}.");

        var note = string.IsNullOrWhiteSpace(request.Note) ? $"Status changed to {target}." : request.Note!.Trim();
        var markDelivered = target == OrderStatus.Delivered;
        var markPaidAsCod = target == OrderStatus.Delivered && order.PaymentMethod == PaymentMethod.Cod;

        await orders.ChangeStatusAsync(orderId, target, note, actorId, markDelivered, markPaidAsCod, ct);

        if (target is OrderStatus.Shipped or OrderStatus.OutForDelivery or OrderStatus.Delivered)
        {
            var deliveryStatus = target switch
            {
                OrderStatus.Shipped => DeliveryStatus.Assigned,
                OrderStatus.OutForDelivery => DeliveryStatus.OutForDelivery,
                _ => DeliveryStatus.Delivered
            };

            await orders.UpsertDeliveryAsync(orderId, deliveryStatus,
                request.AssigneeName, request.AssigneePhone, request.TrackingReference, ct);

            if (!string.IsNullOrWhiteSpace(request.TrackingReference))
            {
                await orders.AddHistoryAsync(orderId, target, $"Tracking: {request.TrackingReference.Trim()}", actorId, ct);
            }
        }

        return (await orders.GetByIdAsync(orderId, ct))!.ToDetail();
    }

    public async Task<Paginated<AdminOrderListItem>> AdminListAsync(
        string? search, string? status, string? paymentStatus, DateTime? from, DateTime? to,
        int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        OrderStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(status, true, out var s)) parsedStatus = s;

        PaymentStatus? parsedPayment = null;
        if (!string.IsNullOrWhiteSpace(paymentStatus) && Enum.TryParse<PaymentStatus>(paymentStatus, true, out var p))
            parsedPayment = p;

        var filter = new AdminOrderFilter(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            parsedStatus,
            parsedPayment,
            from?.Date,
            to?.Date.AddDays(1),
            page,
            pageSize);

        var rows = await orders.ListAdminAsync(filter, ct);
        var items = rows.Items.Select(r => new AdminOrderListItem(
            r.Id,
            r.OrderNumber,
            r.PlacedAt,
            ((OrderStatus)r.Status).ToString(),
            ((PaymentStatus)r.PaymentStatus).ToString(),
            ((PaymentMethod)r.PaymentMethod).ToString(),
            r.GrandTotal,
            r.ItemCount,
            r.CustomerName,
            r.CustomerMobile,
            r.Pincode)).ToArray();

        return new Paginated<AdminOrderListItem>(items, rows.Total, page, pageSize);
    }

    public async Task<AdminOrderDetail> AdminDetailAsync(int orderId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct)
                    ?? throw new DomainException("Order not found.", 404);

        var delivery = await orders.GetDeliveryAsync(orderId, ct);

        return new AdminOrderDetail(
            order.ToDetail(),
            new AdminOrderCustomer(order.UserId, order.CustomerName, order.CustomerMobile, order.CustomerEmail),
            delivery is null
                ? null
                : new AdminOrderDelivery(delivery.Id, delivery.Status.ToString(), delivery.AssigneeName,
                    delivery.AssigneePhone, delivery.TrackingReference, delivery.ZoneName,
                    delivery.DispatchedAt, delivery.DeliveredAt));
    }

    public async Task<string> InvoiceHtmlAsync(int orderId, int? userId, CancellationToken ct = default)
    {
        var order = userId.HasValue
            ? await orders.GetForUserAsync(userId.Value, orderId, ct)
            : await orders.GetByIdAsync(orderId, ct);

        if (order is null) throw new DomainException("Order not found.", 404);

        var config = await settings.GetAllAsync(ct);

        return InvoiceService.BuildHtml(
            order,
            config.GetValueOrDefault("StoreName", "")!,
            config.GetValueOrDefault("BusinessAddress", string.Empty)!,
            config.GetValueOrDefault("SupportEmail", string.Empty)!,
            config.GetValueOrDefault("SupportPhone", string.Empty)!,
            SettingsBal.ParseDecimal(config.GetValueOrDefault("TaxPercent"), 5m));
    }

    public async Task<(byte[] Content, string FileName)> ExportCsvAsync(
        DateTime? from, DateTime? to, CancellationToken ct = default)
    {
        var end = (to ?? DateTime.UtcNow).Date.AddDays(1);
        var start = (from ?? end.AddDays(-30)).Date;

        var rows = await orders.GetOrdersForExportAsync(start, end, ct);

        var csv = new StringBuilder();
        csv.AppendLine("OrderNumber,PlacedAt,Customer,Mobile,Status,PaymentStatus,PaymentMethod,SubTotal,Discount,Delivery,GST,GrandTotal");

        static string Q(string? value) => $"\"{(value ?? string.Empty).Replace("\"", "\"\"")}\"";

        foreach (var order in rows)
        {
            csv.AppendLine(string.Join(",", new[]
            {
                Q(order.OrderNumber),
                order.PlacedAt.ToString("yyyy-MM-dd HH:mm"),
                Q(order.CustomerName),
                Q(order.CustomerMobile),
                order.Status.ToString(),
                order.PaymentStatus.ToString(),
                order.PaymentMethod.ToString(),
                order.SubTotal.ToString("0.00"),
                order.DiscountTotal.ToString("0.00"),
                order.DeliveryFee.ToString("0.00"),
                order.TaxTotal.ToString("0.00"),
                order.GrandTotal.ToString("0.00")
            }));
        }

        var fileName = $"orders-{start:yyyyMMdd}-{end.AddDays(-1):yyyyMMdd}.csv";
        return (Encoding.UTF8.GetBytes(csv.ToString()), fileName);
    }
}
