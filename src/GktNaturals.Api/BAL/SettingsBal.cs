using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;

namespace GktNaturals.Api.BAL;

public class SettingsBal(ISettingsRepository settings)
{
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
    {
        ["StoreName"] = "GKT Naturals",
        ["SupportPhone"] = "+91 75488 33808",
        ["WhatsAppNumber"] = "917548833808",
        ["SupportEmail"] = "info@naturals.com",
        ["BusinessAddress"] = "Madurai, Tamil Nadu, India",
        ["BusinessHours"] = "Mon–Sat, 9:00 AM – 6:00 PM",
        ["TaxPercent"] = "5",
        ["CodEnabled"] = "true",
        ["CodMaxAmount"] = "10000",
        ["UpiEnabled"] = "true",
        ["DefaultDeliveryFee"] = "49",
        ["FreeDeliveryThreshold"] = "999",
        ["ShippingPolicy"] = "Free delivery on every order across India. Dispatched within 1-2 business days.",
    };

    public async Task<Dictionary<string, string>> GetAllAsync(CancellationToken ct = default)
    {
        var stored = await settings.GetAllAsync(ct);
        var result = new Dictionary<string, string>(Defaults);
        foreach (var pair in stored) result[pair.Key] = pair.Value;
        return result;
    }

    public async Task<Dictionary<string, string>> SaveAsync(
        IReadOnlyDictionary<string, string> updates, CancellationToken ct = default)
    {
        await settings.SaveAsync(updates, ct);
        return await GetAllAsync(ct);
    }

    public async Task<SettingsDto> GetDtoAsync(CancellationToken ct = default) => new(await GetAllAsync(ct));

    public async Task<decimal> DecimalAsync(string key, decimal fallback = 0m, CancellationToken ct = default)
    {
        var all = await GetAllAsync(ct);
        return all.TryGetValue(key, out var raw) ? ParseDecimal(raw, fallback) : fallback;
    }

    public async Task<bool> BoolAsync(string key, bool fallback = false, CancellationToken ct = default)
    {
        var all = await GetAllAsync(ct);
        return all.TryGetValue(key, out var raw) ? ParseBool(raw, fallback) : fallback;
    }

    public static decimal ParseDecimal(string? raw, decimal fallback = 0m) =>
        decimal.TryParse(raw, out var value) ? value : fallback;

    public static bool ParseBool(string? raw, bool fallback = false) =>
        bool.TryParse(raw, out var value) ? value : fallback;
}
