using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.Get;

public sealed record GetTicketQuery(long TicketId, AuthenticatedUser User) : IRequest<TicketDto?>;
