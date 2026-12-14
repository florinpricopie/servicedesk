namespace ServiceDesk.Application.Features.Tickets.Contracts;

public interface ITicketConversations
{
    Task<TicketConversation?> FindAsync(long ticketId, CancellationToken cancellationToken);

    // Keep the ticket locked until both message and notification have committed.
    Task<TicketConversation?> LockAsync(long ticketId, CancellationToken cancellationToken);
}
