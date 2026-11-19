using MediatR;
using ServiceDesk.Application.Abstractions.Billing;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Results;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Billing.Checkout;

public sealed class CreateCheckoutHandler(IUserRepository users, ICreditPurchaseRepository purchases, ICheckoutGateway gateway, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCheckoutCommand, BillingResult<CheckoutDto>>
{
    public async Task<BillingResult<CheckoutDto>> Handle(CreateCheckoutCommand request, CancellationToken cancellationToken)
    {
        if (!request.User.IsInRole("Client")) return BillingResult<CheckoutDto>.Failure(BillingError.Forbidden);
        if (!gateway.Enabled) return BillingResult<CheckoutDto>.Failure(BillingError.Disabled);
        var userId = CurrentUser.Id(request.User);
        if (await users.FindByIdAsync(userId, cancellationToken) is null) return BillingResult<CheckoutDto>.Failure(BillingError.Unauthorized);
        var session = await gateway.CreateAsync(userId, cancellationToken);
        if (session is null) return BillingResult<CheckoutDto>.Failure(BillingError.ProviderUnavailable);
        var offer = gateway.Offer;
        purchases.Insert(new CreditPurchase
        {
            SessionId = session.SessionId, UserId = userId,
            AmountMinor = offer.AmountMinor, Currency = offer.Currency, Credits = offer.Credits
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return BillingResult<CheckoutDto>.Success(new(session.Url));
    }
}
