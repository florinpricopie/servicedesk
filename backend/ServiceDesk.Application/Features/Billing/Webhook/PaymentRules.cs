using System.Globalization;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Billing.Webhook;

internal enum PaymentDecision { Mismatch, AlreadyCompleted, TryComplete }

internal static class PaymentRules
{
    // Match the stored offer even on replay. A later configuration change is irrelevant.
    public static PaymentDecision Evaluate(CreditPurchase purchase, CompletedCheckout checkout)
    {
        if (checkout.SessionId != purchase.SessionId ||
            checkout.AmountTotal != purchase.AmountMinor ||
            !string.Equals(checkout.Currency, purchase.Currency, StringComparison.OrdinalIgnoreCase) ||
            checkout.ClientReferenceId != purchase.UserId.ToString(CultureInfo.InvariantCulture))
            return PaymentDecision.Mismatch;

        return purchase.CompletedAt.HasValue ? PaymentDecision.AlreadyCompleted : PaymentDecision.TryComplete;
    }
}
