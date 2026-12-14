using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.Persistence;

public interface ITicketQueries
{
    Task<IReadOnlyList<TicketDto>> ListVisibleAsync(long userId, bool isAgent, CancellationToken cancellationToken);
    Task<TicketDto?> FindVisibleAsync(long ticketId, long userId, bool isAgent, CancellationToken cancellationToken);
}
