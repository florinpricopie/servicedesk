using MediatR;
using ServiceDesk.Application.Abstractions.Billing;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Status;

public sealed class GetBillingStatusHandler(IUserRepository users, ICheckoutGateway gateway)
    : IRequestHandler<GetBillingStatusQuery, BillingResult<BillingStatusDto>>
{
    public async Task<BillingResult<BillingStatusDto>> Handle(GetBillingStatusQuery request, CancellationToken cancellationToken)
    {
        if (!request.User.IsInRole("Client")) return BillingResult<BillingStatusDto>.Failure(BillingError.Forbidden);
        var user = await users.FindByIdAsync(CurrentUser.Id(request.User), cancellationToken);
        return user is null ? BillingResult<BillingStatusDto>.Failure(BillingError.Unauthorized)
            : BillingResult<BillingStatusDto>.Success(new(gateway.Enabled, user.SupportCredits));
    }
}
