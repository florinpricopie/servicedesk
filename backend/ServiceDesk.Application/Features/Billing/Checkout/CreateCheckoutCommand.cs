using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Checkout;

public sealed record CreateCheckoutCommand(ClaimsPrincipal User) : IRequest<BillingResult<CheckoutDto>>;
