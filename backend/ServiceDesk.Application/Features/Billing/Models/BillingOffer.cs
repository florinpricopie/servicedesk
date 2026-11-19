namespace ServiceDesk.Application.Features.Billing.Models;

public sealed record BillingOffer(long AmountMinor, string Currency, int Credits);
