using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Persistence;

namespace ServiceDesk.Application.Features.Tickets.Get;

internal sealed class GetTicketHandler(ITicketQueries tickets) : IRequestHandler<GetTicketQuery, TicketDto?>
{
    public Task<TicketDto?> Handle(GetTicketQuery request, CancellationToken cancellationToken) =>
        tickets.FindVisibleAsync(request.TicketId, request.User.Id,
            request.User.Role == UserRole.Agent, cancellationToken);
}
