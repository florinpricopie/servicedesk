using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Auth.Contracts;
using ServiceDesk.Application.Features.Billing.Gateways;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Billing.Checkout;

using CreateCheckoutResult = Result<CheckoutDto, CreateCheckoutError>;

internal sealed class CreateCheckoutHandler(IUserLookup users, ICreditPurchaseRepository purchases, ICheckoutGateway gateway, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCheckoutCommand, CreateCheckoutResult>
{
    public async Task<CreateCheckoutResult> Handle(CreateCheckoutCommand request, CancellationToken cancellationToken)
    {
        if (request.User.Role != UserRole.Client) return CreateCheckoutResult.Failure(CreateCheckoutError.Forbidden);
        if (!gateway.Enabled) return CreateCheckoutResult.Failure(CreateCheckoutError.Disabled);
        var userId = request.User.Id;
        if (!await users.ExistsAsync(userId, cancellationToken)) return CreateCheckoutResult.Failure(CreateCheckoutError.Unauthorized);
        var session = await gateway.CreateAsync(userId, cancellationToken);
        if (session is null) return CreateCheckoutResult.Failure(CreateCheckoutError.ProviderUnavailable);
        var offer = gateway.Offer;
        purchases.Insert(new CreditPurchase
        {
            SessionId = session.SessionId, UserId = userId,
            AmountMinor = offer.AmountMinor, Currency = offer.Currency, Credits = offer.Credits
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CreateCheckoutResult.Success(new(session.Url));
    }
}
