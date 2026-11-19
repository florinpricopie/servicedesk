using Microsoft.Extensions.Logging;
using ServiceDesk.Application.Abstractions.Billing;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Results;
using Stripe;
using Stripe.Checkout;

namespace ServiceDesk.Infrastructure.Billing;

public sealed class StripeCheckoutGateway(StripeBillingSettings settings, IHttpClient httpClient, ILogger<StripeCheckoutGateway> logger) : ICheckoutGateway
{
    public bool Enabled => settings.Enabled;
    public BillingOffer Offer => settings.Offer;

    public async Task<CreatedCheckout?> CreateAsync(long userId, CancellationToken cancellationToken)
    {
        try
        {
            var service = new SessionService(new StripeClient(settings.SecretKey, httpClient: httpClient));
            var session = await service.CreateAsync(new SessionCreateOptions
            {
                Mode = "payment",
                // Immediate card payments only; async methods need a separate success event.
                PaymentMethodTypes = ["card"],
                SuccessUrl = CheckoutReturnUrl.ForSession(settings.SuccessUrl!),
                CancelUrl = settings.CancelUrl,
                ClientReferenceId = userId.ToString(),
                LineItems = [new SessionLineItemOptions { Quantity = 1, PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = settings.Currency, UnitAmount = settings.AmountMinor,
                    ProductData = new SessionLineItemPriceDataProductDataOptions { Name = $"{settings.Credits} support credits" }
                } }]
            }, cancellationToken: cancellationToken);
            return new(session.Id, session.Url);
        }
        catch (StripeException error)
        {
            logger.LogError(error, "Stripe test checkout could not be created.");
            return null;
        }
    }

    public WebhookReadResult ReadWebhook(string payload, string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature)) return new(null, BillingError.InvalidSignature);
        Event stripeEvent;
        try { stripeEvent = EventUtility.ConstructEvent(payload, signature, settings.WebhookSecret); }
        catch (StripeException) { return new(null, BillingError.InvalidSignature); }
        if (stripeEvent.Livemode) return new(null, BillingError.LiveMode);
        if (stripeEvent.Type != "checkout.session.completed" || stripeEvent.Data.Object is not Session session ||
            session.PaymentStatus != "paid" || session.Mode != "payment") return new(null);
        return new(new(session.Id, session.AmountTotal, session.Currency, session.ClientReferenceId));
    }
}
