using Microsoft.Extensions.Configuration;
using ServiceDesk.Infrastructure.Features.Billing;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Billing;

public sealed class BillingSettingsTests
{
    [Fact]
    public void Live_keys_are_rejected_at_configuration_load()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Stripe:SecretKey"] = "sk_live_test_only_invalid" }).Build();
        Assert.Throws<InvalidOperationException>(() => StripeBillingSettings.Read(config));
    }

    [Fact]
    public void Missing_configuration_disables_checkout_and_retains_default_offer()
    {
        var settings = StripeBillingSettings.Read(new ConfigurationBuilder().Build());
        Assert.False(settings.Enabled);
        Assert.Equal((2500L, "ron", 5), (settings.AmountMinor, settings.Currency, settings.Credits));
    }

    [Fact]
    public void An_api_secret_key_cannot_enable_webhook_processing()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Stripe:SecretKey"] = "sk_test_configuration_only",
            ["Stripe:WebhookSecret"] = "sk_test_misplaced_api_key",
            ["Stripe:SuccessUrl"] = "http://localhost:5173/?checkout=success",
            ["Stripe:CancelUrl"] = "http://localhost:5173/?checkout=cancelled"
        }).Build();
        Assert.False(StripeBillingSettings.Read(config).Enabled);
    }

    [Fact]
    public void A_publishable_key_has_an_actionable_configuration_error()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Stripe:SecretKey"] = "pk_test_configuration_only" }).Build();
        var error = Assert.Throws<InvalidOperationException>(() => StripeBillingSettings.Read(config));
        Assert.Contains("sk_test_", error.Message);
        Assert.DoesNotContain("pk_test_configuration_only", error.Message);
    }

    [Theory]
    [InlineData("http://localhost:5173/?checkout=success", true)]
    [InlineData("https://example.com/return", true)]
    [InlineData("http://example.com/return", false)]
    public void Only_secure_or_loopback_return_urls_enable_checkout(string url, bool enabled)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Stripe:SecretKey"] = "sk_test_config_only", ["Stripe:WebhookSecret"] = "whsec_config_only",
            ["Stripe:SuccessUrl"] = url, ["Stripe:CancelUrl"] = "http://localhost:5173/", ["Stripe:Currency"] = "RON"
        }).Build();
        var settings = StripeBillingSettings.Read(config);
        Assert.Equal(enabled, settings.Enabled);
        Assert.Equal("ron", settings.Currency);
    }
}
