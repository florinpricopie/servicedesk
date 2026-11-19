using Microsoft.EntityFrameworkCore;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.Tickets;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Tickets.Access;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class TicketQueryTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Ticket_reads_are_untracked_and_locked_edit_explicitly_opts_in_to_tracking()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var outsider = await fixture.CreateUserAsync("Client");
        using var client = await fixture.ClientForAsync(owner);
        var ticket = await CreateTicketAsync(client);

        var readOptions = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.ConnectionString).Options;
        await using (var readDb = new AppDbContext(readOptions))
        {
            var queries = new TicketQueries(readDb);
            var listed = Assert.Single(await queries.ListVisibleAsync(owner.Id, false, CancellationToken.None));
            Assert.Equal(ticket.Id, listed.Id);
            Assert.Equal("Test Client", listed.CreatedByName);
            Assert.Null(listed.AssignedToName);
            Assert.Null(await queries.FindVisibleAsync(ticket.Id, outsider.Id, false, CancellationToken.None));
            Assert.Empty(readDb.ChangeTracker.Entries());
        }

        var editOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(fixture.ConnectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options;
        await using var editDb = new AppDbContext(editOptions);
        await using var transaction = await editDb.Database.BeginTransactionAsync();
        var loaded = await new TicketRepository(editDb).FindForUpdateAsync(ticket.Id, CancellationToken.None);
        Assert.NotNull(loaded);
        Assert.Equal(EntityState.Unchanged, editDb.Entry(loaded).State);
    }
}
