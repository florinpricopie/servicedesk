using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.Features.Chat;
using ServiceDesk.Infrastructure.Features.Tickets;
using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Domain;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Chat;

public sealed class ChatQueryTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Participants_and_messages_are_projected_without_tracking_entities()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var send = await ownerClient.PostAsJsonAsync($"/api/tickets/{ticket.Id}/messages", new { content = "Projected message" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var sent = (await send.Content.ReadFromJsonAsync<MessageDto>(TestCancellation))!;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        var queries = new ChatQueries(db);
        var participants = await new TicketRepository(db).FindAsync(ticket.Id, CancellationToken.None);
        Assert.Equal(new TicketConversation(owner.Id, agent.Id, TicketStatus.InProgress), participants);
        var item = Assert.Single(await queries.ListMessagesAsync(ticket.Id, CancellationToken.None));
        Assert.Equal(sent.Id, item.Id);
        Assert.Equal("Test Client", item.AuthorName);
        Assert.Equal("Projected message", item.Content);
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
