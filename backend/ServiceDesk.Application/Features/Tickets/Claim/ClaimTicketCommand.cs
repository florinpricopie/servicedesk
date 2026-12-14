using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk.Application.Features.Tickets.Claim;

public sealed record ClaimTicketCommand(long TicketId, AuthenticatedUser User) : IRequest<Result<TicketChange, ClaimTicketError>>;

public enum ClaimTicketError { Forbidden, Unavailable }
