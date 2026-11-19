using ServiceDesk.Application.Features.Billing.Models;

namespace ServiceDesk.Application.Abstractions.Billing;

public interface ICheckoutGateway
{
    bool Enabled { get; }
    BillingOffer Offer { get; }
    Task<CreatedCheckout?> CreateAsync(long userId, CancellationToken cancellationToken);
    WebhookReadResult ReadWebhook(string payload, string? signature);
}
