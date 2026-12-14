using ServiceDesk.Api.Features.Billing.Checkout;
using ServiceDesk.Api.Features.Billing.GetBalance;
using ServiceDesk.Api.Features.Billing.GetCheckoutStatus;
using ServiceDesk.Api.Features.Billing.Webhook;

namespace ServiceDesk.Api.Features.Billing;

internal static class BillingEndpoints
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
