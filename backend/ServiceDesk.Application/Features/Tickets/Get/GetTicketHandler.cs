using MediatR;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Tickets;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.Get;

public sealed class GetTicketHandler(ITicketQueries tickets) : IRequestHandler<GetTicketQuery, TicketDto?>
{
    public Task<TicketDto?> Handle(GetTicketQuery request, CancellationToken cancellationToken) =>
        tickets.FindVisibleAsync(request.TicketId, CurrentUser.Id(request.User),
            request.User.IsInRole("Agent"), cancellationToken);
}
