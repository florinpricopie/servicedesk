using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Resolve;

public sealed record ResolveTicketCommand(long TicketId, TicketStatus? Status, AuthenticatedUser User)
    : IRequest<Result<TicketChange, ResolveTicketError>>;

public enum ResolveTicketError { Forbidden, InvalidStatus, NotFound, NotInProgress }
