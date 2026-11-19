using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Status;

public sealed class GetCheckoutStatusHandler(ICreditPurchaseRepository purchases)
    : IRequestHandler<GetCheckoutStatusQuery, BillingResult<CheckoutStatusDto>>
{
    public async Task<BillingResult<CheckoutStatusDto>> Handle(GetCheckoutStatusQuery request, CancellationToken cancellationToken)
    {
        if (!request.User.IsInRole("Client")) return BillingResult<CheckoutStatusDto>.Failure(BillingError.Forbidden);
        var purchase = await purchases.FindBySessionIdAsync(request.SessionId, cancellationToken);
        if (purchase is null || purchase.UserId != CurrentUser.Id(request.User))
            return BillingResult<CheckoutStatusDto>.Failure(BillingError.PurchaseNotFound);
        return BillingResult<CheckoutStatusDto>.Success(new(purchase.CompletedAt is not null));
    }
}
