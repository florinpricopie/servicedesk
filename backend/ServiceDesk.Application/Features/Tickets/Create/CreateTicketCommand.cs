using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk.Application.Features.Tickets.Create;

public sealed record CreateTicketCommand(
    string Title,
    string Description,
    string Category,
    string Priority,
    ClaimsPrincipal User) : IRequest<TicketResult<TicketDto>>;
