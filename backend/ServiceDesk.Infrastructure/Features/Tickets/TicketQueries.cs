using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Common.Specifications;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Application.Features.Tickets.Specifications;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Tickets;

internal sealed class TicketQueries(AppDbContext db) : ITicketQueries
{
    public async Task<IReadOnlyList<TicketDto>> ListVisibleAsync(long userId, bool isAgent, CancellationToken cancellationToken) =>
        await Project(Matching(new TicketVisibilitySpecification(userId, isAgent))
                .OrderByDescending(ticket => ticket.CreatedAt))
            .ToListAsync(cancellationToken);

    public Task<TicketDto?> FindVisibleAsync(long ticketId, long userId, bool isAgent, CancellationToken cancellationToken) =>
        Project(Matching(new TicketVisibilitySpecification(userId, isAgent))
                .Where(ticket => ticket.Id == ticketId))
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<Ticket> Matching(ISpecification<Ticket> specification) =>
        db.Tickets.AsNoTracking().Where(specification.Criteria);

    private static IQueryable<TicketDto> Project(IQueryable<Ticket> tickets) => tickets.Select(ticket => new TicketDto(
        ticket.Id, ticket.Title, ticket.Description, ticket.Category, ticket.Priority, ticket.StatusId, ticket.CreatedAt,
        ticket.CreatedById, ticket.CreatedBy.Name, ticket.AssignedToId,
        ticket.AssignedTo == null ? null : ticket.AssignedTo.Name));
}
