using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Models;

public sealed record WebhookReadResult(CompletedCheckout? Checkout, BillingError? Error = null);
