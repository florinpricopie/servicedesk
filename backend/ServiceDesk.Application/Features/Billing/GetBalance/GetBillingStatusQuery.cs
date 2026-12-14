using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Billing.Models;

namespace ServiceDesk.Application.Features.Billing.GetBalance;

public sealed record GetBillingStatusQuery(AuthenticatedUser User) : IRequest<Result<BillingStatusDto, GetBillingStatusError>>;

public enum GetBillingStatusError { Forbidden, Unauthorized }
