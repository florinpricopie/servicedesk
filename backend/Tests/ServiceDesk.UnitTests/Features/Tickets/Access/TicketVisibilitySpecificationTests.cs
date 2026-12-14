using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Tickets.Specifications;
using ServiceDesk.Infrastructure;
using Xunit;
using static ServiceDesk.UnitTests.Support.DomainTestData;

namespace ServiceDesk.UnitTests.Features.Tickets.Access;

public sealed class TicketVisibilitySpecificationTests
{
    [Fact]
    public void Client_visibility_is_limited_to_own_tickets()
    {
        using var db = Db();
        db.Tickets.AddRange(Ticket(1, 3), Ticket(2, 3));
        db.SaveChanges();
        var specification = new TicketVisibilitySpecification(1, isAgent: false);
        var visible = db.Tickets.Where(specification.Criteria).ToList();
        Assert.Single(visible);
        Assert.Equal(1, visible[0].CreatedById);
    }

    [Fact]
    public void Agent_visibility_includes_open_queue_and_own_assignments_only()
    {
        using var db = Db();
        db.Tickets.AddRange(Ticket(1, null, "Open"), Ticket(1, 3), Ticket(1, 4));
        db.SaveChanges();
        var specification = new TicketVisibilitySpecification(3, isAgent: true);
        var visible = db.Tickets.Where(specification.Criteria).ToList();
        Assert.Equal(2, visible.Count);
        Assert.DoesNotContain(visible, ticket => ticket.AssignedToId == 4);
    }

    private static AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
