using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.Domain;
using GktNaturals.Api.Infrastructure;

namespace GktNaturals.Api.BAL;

public class PaymentBal(IOrderRepository orders, SettingsBal settings, PaymentOptions options)
{
    public string Sign(string payload)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.WebhookSecret), Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public bool VerifySignature(string payload, string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature)) return false;
        var expected = Encoding.UTF8.GetBytes(Sign(payload));
        var actual = Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant());
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    public (string GatewayOrderId, string UpiIntent, string ConfirmUrl) CreateUpiSession(decimal amount, string orderNumber)
    {
        var gatewayOrderId = $"upi_{Guid.NewGuid():N}";
        var intent = $"upi://pay?pa={Uri.EscapeDataString(options.PayeeVpa)}&pn={Uri.EscapeDataString(options.PayeeName)}" +
                     $"&am={amount:0.00}&cu=INR&tn={Uri.EscapeDataString("" + orderNumber)}";
        return (gatewayOrderId, intent, $"/api/payments/upi/simulate?gatewayOrderId={gatewayOrderId}");
    }

    public async Task<PaymentInitiationDto> InitiateUpiAsync(int userId, int orderId, CancellationToken ct = default)
    {
        var order = await orders.GetForUserAsync(userId, orderId, ct)
                    ?? throw new DomainException("Order not found.", 404);

        if (order.PaymentStatus == PaymentStatus.Paid) throw new DomainException("This order is already paid.");
        if (order.Status is OrderStatus.Cancelled or OrderStatus.Returned)
            throw new DomainException("This order is closed.");

        var payment = order.Payments.FirstOrDefault(p => p.Method == PaymentMethod.Upi && p.Status != PaymentStatus.Paid);

        if (payment is null)
        {
            payment = new Payment
            {
                OrderId = order.Id,
                Method = PaymentMethod.Upi,
                Amount = order.GrandTotal,
                Status = PaymentStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };
            payment.Id = await orders.CreatePaymentAsync(payment, ct);
        }

        var session = CreateUpiSession(payment.Amount, order.OrderNumber);
        payment.GatewayOrderId = session.GatewayOrderId;
        payment.Status = PaymentStatus.Pending;
        payment.FailureReason = null;
        await orders.UpdatePaymentAsync(payment, ct);

        return new PaymentInitiationDto(payment.Id, session.GatewayOrderId, payment.Amount, session.UpiIntent, session.ConfirmUrl);
    }

    public async Task<PaymentDto[]> ForOrderAsync(int userId, bool isAdmin, int orderId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct);
        if (order is null || (!isAdmin && order.UserId != userId)) return [];

        return order.Payments
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => p.ToDto())
            .ToArray();
    }

    /// <summary>The browser redirect is never trusted; only a signed callback settles a payment.</summary>
    public async Task<PaymentWebhookResult> HandleCallbackAsync(
        string rawPayload, string? signature, string? gatewayOrderId, string? gatewayPaymentId, string? status,
        CancellationToken ct = default)
    {
        if (!VerifySignature(rawPayload, signature))
            throw new DomainException("Invalid payment signature.", 401);

        if (string.IsNullOrWhiteSpace(gatewayOrderId) || string.IsNullOrWhiteSpace(status))
            throw new DomainException("Malformed payment callback.");

        var payment = await orders.GetPaymentByGatewayOrderAsync(gatewayOrderId, ct)
                      ?? throw new DomainException("Unknown payment reference.", 404);

        if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
        {
            if (payment.Status != PaymentStatus.Paid)
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureReason = status;
                payment.GatewayResponse = rawPayload;
                await orders.UpdatePaymentAsync(payment, ct);
                await orders.SettlePaymentAsync(payment.Id, payment.OrderId, 0, (int)PaymentStatus.Failed, null, ct);
            }

            return new PaymentWebhookResult("failed", payment.OrderId);
        }

        if (payment.Status == PaymentStatus.Paid)
            return new PaymentWebhookResult("paid", payment.OrderId);

        payment.Status = PaymentStatus.Paid;
        payment.GatewayPaymentId = gatewayPaymentId ?? $"pay_{Guid.NewGuid():N}";
        payment.PaidAt = DateTime.UtcNow;
        payment.GatewayResponse = rawPayload;
        await orders.UpdatePaymentAsync(payment, ct);

        var order = await orders.GetByIdAsync(payment.OrderId, ct);
        var newStatus = order is not null && order.Status == OrderStatus.Placed
            ? (int)OrderStatus.Confirmed
            : 0;

        await orders.SettlePaymentAsync(payment.Id, payment.OrderId, newStatus, (int)PaymentStatus.Paid,
            $"UPI payment received ({payment.GatewayPaymentId}).", ct);

        return new PaymentWebhookResult("paid", payment.OrderId);
    }

    /// <summary>Development-only helper that signs a callback exactly like the gateway would.</summary>
    public async Task<(string Status, int? OrderId)> SimulateAsync(
        int userId, string gatewayOrderId, string outcome, CancellationToken ct = default)
    {
        if (!options.AllowSimulation) throw new DomainException("Payment simulation is disabled.", 404);

        var payment = await orders.GetPaymentByGatewayOrderAsync(gatewayOrderId, ct)
                      ?? throw new DomainException("Payment session not found.", 404);
        var order = await orders.GetByIdAsync(payment.OrderId, ct);
        if (order is null || order.UserId != userId) throw new DomainException("Payment session not found.", 404);

        var payload = JsonSerializer.Serialize(new
        {
            gatewayOrderId,
            gatewayPaymentId = $"pay_{Guid.NewGuid():N}",
            status = outcome
        });

        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        var result = await HandleCallbackAsync(
            payload,
            Sign(payload),
            gatewayOrderId,
            root.GetProperty("gatewayPaymentId").GetString(),
            outcome,
            ct);

        var reloaded = await orders.GetByIdAsync(payment.OrderId, ct);
        return (reloaded?.Payments.FirstOrDefault(p => p.Id == payment.Id)?.Status.ToString() ?? result.Status,
            result.OrderId);
    }

    public async Task<SettingsDto> OptionsAsync(CancellationToken ct = default)
    {
        var all = await settings.GetAllAsync(ct);
        return new SettingsDto(new Dictionary<string, string>
        {
            ["CodEnabled"] = all.GetValueOrDefault("CodEnabled", "true")!,
            ["CodMaxAmount"] = all.GetValueOrDefault("CodMaxAmount", "10000")!,
            ["UpiEnabled"] = all.GetValueOrDefault("UpiEnabled", "true")!,
            ["UpiPayee"] = options.PayeeVpa
        });
    }
}
