using MediatR;
using ServiceDesk.Application.Abstractions.Billing;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Webhook;

public sealed class ProcessBillingWebhookHandler(ICheckoutGateway gateway, ICreditPurchaseRepository purchases, IUserRepository users, IUnitOfWork unitOfWork)
    : IRequestHandler<ProcessBillingWebhookCommand, BillingError?>
{
    public async Task<BillingError?> Handle(ProcessBillingWebhookCommand request, CancellationToken cancellationToken)
    {
        if (!gateway.Enabled) return BillingError.Disabled;
        var verified = gateway.ReadWebhook(request.Payload, request.Signature);
        if (verified.Error is not null) return verified.Error;
        if (verified.Checkout is not { } checkout) return null;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var purchase = await purchases.FindBySessionIdAsync(checkout.SessionId, cancellationToken);
        // The provider can deliver before checkout's local insert has committed; allow retry.
        if (purchase is null) return BillingError.PurchasePending;
        if (checkout.AmountTotal != purchase.AmountMinor ||
            !string.Equals(checkout.Currency, purchase.Currency, StringComparison.OrdinalIgnoreCase) ||
            checkout.ClientReferenceId != purchase.UserId.ToString()) return BillingError.PurchaseMismatch;
        if (await purchases.TryCompleteAsync(purchase.Id, cancellationToken))
        {
            if (!await users.TryAddCreditsAsync(purchase.UserId, purchase.Credits, cancellationToken))
                throw new InvalidOperationException("The purchase owner could not be credited.");
        }
        await transaction.CommitAsync(cancellationToken);
        return null;
    }
}
