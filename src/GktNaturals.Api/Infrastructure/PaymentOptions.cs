namespace GktNaturals.Api.Infrastructure;

public class PaymentOptions
{
    public string PayeeVpa { get; set; } = "naturals@upi";
    public string PayeeName { get; set; } = "";
    public string WebhookSecret { get; set; } = "development-upi-secret";
    public bool AllowSimulation { get; set; } = true;
}
