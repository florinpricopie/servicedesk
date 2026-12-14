using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Billing.Models;

namespace ServiceDesk.Application.Features.Billing.GetCheckoutStatus;

public sealed record GetCheckoutStatusQuery(string SessionId, AuthenticatedUser User) : IRequest<Result<CheckoutStatusDto, GetCheckoutStatusError>>;

public enum GetCheckoutStatusError { Forbidden, PurchaseNotFound }
