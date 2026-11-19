using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.List;

public sealed record ListTicketsQuery(ClaimsPrincipal User) : IRequest<IReadOnlyList<TicketDto>>;
