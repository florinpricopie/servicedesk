using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk.Application.Features.Tickets.Reopen;

public sealed record ReopenTicketCommand(long TicketId, AuthenticatedUser User)
    : IRequest<Result<TicketChange, ReopenTicketError>>;

public enum ReopenTicketError { Forbidden, NotFound, NotResolved }
