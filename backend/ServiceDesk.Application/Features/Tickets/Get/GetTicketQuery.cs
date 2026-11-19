using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.Get;

public sealed record GetTicketQuery(long TicketId, ClaimsPrincipal User) : IRequest<TicketDto?>;
