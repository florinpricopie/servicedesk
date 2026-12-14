using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Persistence;

namespace ServiceDesk.Application.Features.Billing.GetCheckoutStatus;

using GetCheckoutStatusResult = Result<CheckoutStatusDto, GetCheckoutStatusError>;

internal sealed class GetCheckoutStatusHandler(ICreditPurchaseRepository purchases)
    : IRequestHandler<GetCheckoutStatusQuery, GetCheckoutStatusResult>
{
    public async Task<GetCheckoutStatusResult> Handle(GetCheckoutStatusQuery request, CancellationToken cancellationToken)
    {
        if (request.User.Role != UserRole.Client) return GetCheckoutStatusResult.Failure(GetCheckoutStatusError.Forbidden);
        var purchase = await purchases.FindBySessionIdAsync(request.SessionId, cancellationToken);
        if (purchase is null || purchase.UserId != request.User.Id)
            return GetCheckoutStatusResult.Failure(GetCheckoutStatusError.PurchaseNotFound);
        return GetCheckoutStatusResult.Success(new(purchase.CompletedAt is not null));
    }
}
