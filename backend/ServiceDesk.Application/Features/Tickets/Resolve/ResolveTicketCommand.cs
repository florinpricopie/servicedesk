using System.Security.Claims;
using MediatR;
using ServiceDesk.Domain;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk.Application.Features.Tickets.Resolve;

public sealed record ResolveTicketCommand(long TicketId, TicketStatus? Status, ClaimsPrincipal User)
    : IRequest<TicketResult<TicketChange>>;
