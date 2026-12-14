using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Webhook;
using ServiceDesk.Domain;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Billing.Webhook;

public sealed class PaymentRulesTests
{
    private readonly CreditPurchase purchase = new()
    {
        SessionId = "checkout", UserId = 42, Currency = "ron", AmountMinor = 2500, Credits = 5
    };
    private readonly CompletedCheckout payment = new("checkout", 2500, "RON", "42");

    [Fact]
    public void Matching_payment_is_eligible_only_until_completion()
    {
        Assert.Equal(PaymentDecision.TryComplete, PaymentRules.Evaluate(purchase, payment));
        purchase.CompletedAt = DateTime.UnixEpoch;
        Assert.Equal(PaymentDecision.AlreadyCompleted, PaymentRules.Evaluate(purchase, payment));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mismatched_or_missing_fields_are_rejected_even_on_replay(bool completed)
    {
        if (completed) purchase.CompletedAt = DateTime.UnixEpoch;
        foreach (var invalid in new[]
        {
            payment with { SessionId = "other" },
            payment with { Currency = "eur" }, payment with { Currency = null },
            payment with { AmountTotal = 2499 }, payment with { AmountTotal = null },
            payment with { ClientReferenceId = "43" }, payment with { ClientReferenceId = null }
        })
            Assert.Equal(PaymentDecision.Mismatch, PaymentRules.Evaluate(purchase, invalid));
    }
}
