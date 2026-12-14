using Microsoft.Extensions.Configuration;
using ServiceDesk.Application.Features.Billing.Models;

namespace ServiceDesk.Infrastructure.Features.Billing;

internal sealed record StripeBillingSettings(string? SecretKey, string? WebhookSecret, string? SuccessUrl, string? CancelUrl, long AmountMinor, string Currency, int Credits)
{
    public bool Enabled => SecretKey?.StartsWith("sk_test_", StringComparison.Ordinal) == true && WebhookSecret?.StartsWith("whsec_", StringComparison.Ordinal) == true
        && Uri.TryCreate(SuccessUrl, UriKind.Absolute, out var success) && (success.Scheme == "https" || (success.Scheme == "http" && success.IsLoopback))
        && Uri.TryCreate(CancelUrl, UriKind.Absolute, out var cancel) && (cancel.Scheme == "https" || (cancel.Scheme == "http" && cancel.IsLoopback))
        && AmountMinor > 0 && Credits > 0 && Currency.Length == 3;

    public BillingOffer Offer => new(AmountMinor, Currency, Credits);

    public static StripeBillingSettings Read(IConfiguration configuration)
    {
        var key = configuration["Stripe:SecretKey"];
        if (!string.IsNullOrWhiteSpace(key) && !key.StartsWith("sk_test_", StringComparison.Ordinal))
            throw new InvalidOperationException("Stripe:SecretKey must be a test secret key (sk_test_...), not a publishable key. Configure it in .env or leave it empty to disable checkout.");
        return new(key, configuration["Stripe:WebhookSecret"], configuration["Stripe:SuccessUrl"], configuration["Stripe:CancelUrl"],
            configuration.GetValue<long?>("Stripe:AmountMinor") ?? 2500,
            (configuration["Stripe:Currency"] ?? "ron").ToLowerInvariant(), configuration.GetValue<int?>("Stripe:CreditsPerPurchase") ?? 5);
    }
}
