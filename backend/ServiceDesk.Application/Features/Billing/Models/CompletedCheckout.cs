namespace ServiceDesk.Application.Features.Billing.Models;

// Provider-verified payment data. SDK types and event names stay in Infrastructure.
public sealed record CompletedCheckout(string SessionId, long? AmountTotal, string? Currency, string? ClientReferenceId);
