using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Billing.Models;

namespace ServiceDesk.Application.Features.Billing.Checkout;

public sealed record CreateCheckoutCommand(AuthenticatedUser User) : IRequest<Result<CheckoutDto, CreateCheckoutError>>;

public enum CreateCheckoutError { Forbidden, Unauthorized, Disabled, ProviderUnavailable }
