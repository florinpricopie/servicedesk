using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk.Application.Features.Tickets.Cancel;

public sealed record CancelTicketCommand(long TicketId, AuthenticatedUser User)
    : IRequest<Result<TicketChange, CancelTicketError>>;

public enum CancelTicketError { Forbidden, NotFound, NotCancellable }
