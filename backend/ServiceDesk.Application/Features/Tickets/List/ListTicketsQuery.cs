using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.List;

public sealed record ListTicketsQuery(AuthenticatedUser User) : IRequest<IReadOnlyList<TicketDto>>;
