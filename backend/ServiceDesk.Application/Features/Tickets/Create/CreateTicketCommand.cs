using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.Create;

public sealed record CreateTicketCommand(
    string Title,
    string Description,
    string Category,
    string Priority,
    AuthenticatedUser User) : IRequest<Result<TicketDto, CreateTicketError>>;

public enum CreateTicketError { Forbidden, InvalidTicket, NoCredits }
