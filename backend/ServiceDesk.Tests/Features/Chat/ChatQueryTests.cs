using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.Chat;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Chat;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class ChatQueryTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Participants_and_messages_are_projected_without_tracking_entities()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var send = await ownerClient.PostAsJsonAsync($"/api/tickets/{ticket.Id}/messages", new { content = "Projected message" });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var sent = (await send.Content.ReadFromJsonAsync<MessageDto>())!;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        var queries = new ChatQueries(db);
        var participants = await queries.FindParticipantsAsync(ticket.Id, CancellationToken.None);
        Assert.Equal(new ConversationParticipants(owner.Id, agent.Id), participants);
        var item = Assert.Single(await queries.ListMessagesAsync(ticket.Id, CancellationToken.None));
        Assert.Equal(sent.Id, item.Id);
        Assert.Equal("Test Client", item.AuthorName);
        Assert.Equal("Projected message", item.Content);
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
