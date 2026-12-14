using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Persistence;

namespace ServiceDesk.Application.Features.Tickets.List;

internal sealed class ListTicketsHandler(ITicketQueries tickets)
    : IRequestHandler<ListTicketsQuery, IReadOnlyList<TicketDto>>
{
    public Task<IReadOnlyList<TicketDto>> Handle(ListTicketsQuery request, CancellationToken cancellationToken) =>
        tickets.ListVisibleAsync(request.User.Id, request.User.Role == UserRole.Agent, cancellationToken);
}
