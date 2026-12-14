using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Tickets;

internal sealed class TicketRepository(AppDbContext db) : ITicketRepository
{
    public Task<TicketConversation?> FindAsync(long ticketId, CancellationToken cancellationToken) =>
        Conversation(db.Tickets.Where(ticket => ticket.Id == ticketId), cancellationToken);

    public Task<TicketConversation?> LockAsync(long ticketId, CancellationToken cancellationToken) =>
        Conversation(Locked(ticketId), cancellationToken);

    private static Task<TicketConversation?> Conversation(IQueryable<Ticket> tickets, CancellationToken cancellationToken) =>
        tickets.AsNoTracking()
            .Select(ticket => new TicketConversation(ticket.CreatedById, ticket.AssignedToId, ticket.StatusId))
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<Ticket> Locked(long ticketId)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A transaction is required to lock a ticket.");

        return db.Tickets
            .FromSqlInterpolated($"SELECT * FROM \"Tickets\" WHERE \"Id\" = {ticketId} FOR UPDATE");
    }

    public Task<Ticket?> FindForUpdateAsync(long ticketId, CancellationToken cancellationToken) =>
        Locked(ticketId).AsTracking()
            .Include(ticket => ticket.CreatedBy).Include(ticket => ticket.AssignedTo)
            .FirstOrDefaultAsync(cancellationToken);

    public void Insert(Ticket ticket) => db.Tickets.Add(ticket);

    // The ticket was loaded for this unit of work; mark only the changed column,
    // rather than updating the included user entities or every ticket field.
    public void UpdateStatus(Ticket ticket) => db.Entry(ticket).Property(item => item.StatusId).IsModified = true;

    public async Task<bool> TryClaimOpenAsync(long ticketId, long agentId, CancellationToken cancellationToken) =>
        await db.Tickets.Where(ticket => ticket.Id == ticketId && ticket.StatusId == TicketStatus.Open && ticket.AssignedToId == null)
            .ExecuteUpdateAsync(set => set.SetProperty(ticket => ticket.AssignedToId, agentId)
                .SetProperty(ticket => ticket.StatusId, TicketStatus.InProgress), cancellationToken) > 0;
}
