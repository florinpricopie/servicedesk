using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Billing.Gateways;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Persistence;

namespace ServiceDesk.Application.Features.Billing.GetBalance;

using GetBillingStatusResult = Result<BillingStatusDto, GetBillingStatusError>;

internal sealed class GetBillingStatusHandler(ICreditRepository credits, ICheckoutGateway gateway)
    : IRequestHandler<GetBillingStatusQuery, GetBillingStatusResult>
{
    public async Task<GetBillingStatusResult> Handle(GetBillingStatusQuery request, CancellationToken cancellationToken)
    {
        if (request.User.Role != UserRole.Client) return GetBillingStatusResult.Failure(GetBillingStatusError.Forbidden);
        var balance = await credits.FindBalanceAsync(request.User.Id, cancellationToken);
        return balance is null ? GetBillingStatusResult.Failure(GetBillingStatusError.Unauthorized)
            : GetBillingStatusResult.Success(new(gateway.Enabled, balance.Value));
    }
}
