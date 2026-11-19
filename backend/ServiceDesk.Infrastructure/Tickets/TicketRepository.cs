using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Tickets;

public sealed class TicketRepository(AppDbContext db) : ITicketRepository
{
    public Task<Ticket?> FindForUpdateAsync(long ticketId, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A transaction is required to lock a ticket.");

        return db.Tickets
            .FromSqlInterpolated($"SELECT * FROM \"Tickets\" WHERE \"Id\" = {ticketId} FOR UPDATE")
            .AsTracking()
            .Include(ticket => ticket.CreatedBy).Include(ticket => ticket.AssignedTo)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public void Insert(Ticket ticket) => db.Tickets.Add(ticket);

    // The ticket was loaded for this unit of work; mark only the changed column,
    // rather than updating the included user entities or every ticket field.
    public void UpdateStatus(Ticket ticket) => db.Entry(ticket).Property(item => item.StatusId).IsModified = true;

    public async Task<bool> TryClaimOpenAsync(long ticketId, long agentId, CancellationToken cancellationToken) =>
        await db.Tickets.Where(ticket => ticket.Id == ticketId && ticket.StatusId == TicketStatus.Open && ticket.AssignedToId == null)
            .ExecuteUpdateAsync(set => set.SetProperty(ticket => ticket.AssignedToId, agentId)
                .SetProperty(ticket => ticket.StatusId, TicketStatus.InProgress), cancellationToken) > 0;
}
