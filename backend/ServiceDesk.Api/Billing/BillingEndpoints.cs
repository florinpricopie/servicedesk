namespace ServiceDesk;

public static class BillingEndpoints
{
    public static void MapBillingEndpoints(this WebApplication app)
    {
        var billing = app.MapGroup("/api/billing");
        billing.MapBillingStatus();
        billing.MapCheckoutStatus();
        billing.MapCreateCheckout();
        billing.MapBillingWebhook();
    }
}
