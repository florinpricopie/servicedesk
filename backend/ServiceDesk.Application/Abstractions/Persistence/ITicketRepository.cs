using ServiceDesk.Domain;

namespace ServiceDesk.Application.Abstractions.Persistence;

public interface ITicketRepository
{
    // Requires an active unit-of-work transaction. The entity is tracked by that unit of work,
    // and its row remains locked until the transaction completes.
    Task<Ticket?> FindForUpdateAsync(long ticketId, CancellationToken cancellationToken);
    void Insert(Ticket ticket);
    void UpdateStatus(Ticket ticket);
    Task<bool> TryClaimOpenAsync(long ticketId, long agentId, CancellationToken cancellationToken);
}
