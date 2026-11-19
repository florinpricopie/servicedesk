namespace ServiceDesk.Application.Features.Billing.Models;

// Completed means the local credit grant committed, not merely that the browser returned.
public sealed record CheckoutStatusDto(bool Completed);
