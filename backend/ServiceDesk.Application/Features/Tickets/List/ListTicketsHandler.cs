using MediatR;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Tickets;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.List;

public sealed class ListTicketsHandler(ITicketQueries tickets)
    : IRequestHandler<ListTicketsQuery, IReadOnlyList<TicketDto>>
{
    public Task<IReadOnlyList<TicketDto>> Handle(ListTicketsQuery request, CancellationToken cancellationToken) =>
        tickets.ListVisibleAsync(CurrentUser.Id(request.User), request.User.IsInRole("Agent"), cancellationToken);
}
