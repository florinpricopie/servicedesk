using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Persistence;

public interface ITicketRepository : ITicketConversations
{
    Task<Ticket?> FindForUpdateAsync(long ticketId, CancellationToken cancellationToken);
    void Insert(Ticket ticket);
    void UpdateStatus(Ticket ticket);
    Task<bool> TryClaimOpenAsync(long ticketId, long agentId, CancellationToken cancellationToken);
}
