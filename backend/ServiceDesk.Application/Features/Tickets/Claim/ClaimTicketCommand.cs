using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk.Application.Features.Tickets.Claim;

public sealed record ClaimTicketCommand(long TicketId, ClaimsPrincipal User) : IRequest<TicketResult<TicketChange>>;
