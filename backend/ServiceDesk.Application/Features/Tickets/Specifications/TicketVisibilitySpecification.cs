using System.Linq.Expressions;
using ServiceDesk.Application.Abstractions.Specifications;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Specifications;

public sealed class TicketVisibilitySpecification : ISpecification<Ticket>
{
    public TicketVisibilitySpecification(long userId, bool isAgent)
    {
        Criteria = isAgent
            ? ticket => ticket.StatusId == TicketStatus.Open || ticket.AssignedToId == userId
            : ticket => ticket.CreatedById == userId;
    }

    public Expression<Func<Ticket, bool>> Criteria { get; }
}
