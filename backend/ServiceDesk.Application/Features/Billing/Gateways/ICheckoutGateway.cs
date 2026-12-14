using ServiceDesk.Application.Features.Billing.Models;

namespace ServiceDesk.Application.Features.Billing.Gateways;

public interface ICheckoutGateway
{
    bool Enabled { get; }
    BillingOffer Offer { get; }
    Task<CreatedCheckout?> CreateAsync(long userId, CancellationToken cancellationToken);
    WebhookReadResult ReadWebhook(string payload, string? signature);
}
