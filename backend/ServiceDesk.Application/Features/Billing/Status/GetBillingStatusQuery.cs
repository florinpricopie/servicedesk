using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk.Application.Features.Billing.Status;

public sealed record GetBillingStatusQuery(ClaimsPrincipal User) : IRequest<BillingResult<BillingStatusDto>>;
