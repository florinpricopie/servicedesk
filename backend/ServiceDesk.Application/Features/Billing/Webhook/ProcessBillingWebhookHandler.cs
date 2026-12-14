using MediatR;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Features.Billing.Gateways;
using ServiceDesk.Application.Features.Billing.Persistence;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Webhook;

internal sealed class ProcessBillingWebhookHandler(ICheckoutGateway gateway, ICreditPurchaseRepository purchases, ICreditRepository credits, IUnitOfWork unitOfWork)
    : IRequestHandler<ProcessBillingWebhookCommand, WebhookError?>
{
    public async Task<WebhookError?> Handle(ProcessBillingWebhookCommand request, CancellationToken cancellationToken)
    {
        if (!gateway.Enabled) return WebhookError.Disabled;
        var verified = gateway.ReadWebhook(request.Payload, request.Signature);
        if (verified.Error is not null) return verified.Error;
        if (verified.Checkout is not { } checkout) return null;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var purchase = await purchases.FindBySessionIdAsync(checkout.SessionId, cancellationToken);
        // The provider can deliver before checkout's local insert has committed; allow retry.
        if (purchase is null) return WebhookError.PurchasePending;
        switch (PaymentRules.Evaluate(purchase, checkout))
        {
            case PaymentDecision.Mismatch:
                return WebhookError.PurchaseMismatch;
            case PaymentDecision.AlreadyCompleted:
                return null;
            case PaymentDecision.TryComplete:
                // Concurrent deliveries can both observe a pending purchase. Only one update wins.
                if (await purchases.TryCompleteAsync(purchase.Id, cancellationToken) &&
                    !await credits.TryAddCreditsAsync(purchase.UserId, purchase.Credits, cancellationToken))
                    throw new InvalidOperationException("The purchase owner could not be credited.");
                break;
            default:
                throw new InvalidOperationException("Unknown payment decision.");
        }
        await transaction.CommitAsync(cancellationToken);
        return null;
    }
}
