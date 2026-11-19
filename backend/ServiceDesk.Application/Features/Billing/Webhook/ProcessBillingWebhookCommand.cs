using MediatR;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Webhook;

public sealed record ProcessBillingWebhookCommand(string Payload, string? Signature) : IRequest<BillingError?>;
