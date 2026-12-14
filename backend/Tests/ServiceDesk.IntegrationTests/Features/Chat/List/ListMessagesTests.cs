using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.SignalRTestSupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Chat.List;

public sealed class ListMessagesTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Messages_with_equal_timestamps_are_returned_by_id()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        var path = $"/api/tickets/{ticket.Id}/messages";
        var ids = new List<long>();
        foreach (var (client, content) in new[] { (ownerClient, "First"), (agentClient, "Second"), (ownerClient, "Third") })
        {
            using var response = await client.PostAsJsonAsync(path, new { content }, TestCancellation);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            ids.Add((await response.Content.ReadFromJsonAsync<MessageDto>(TestCancellation))!.Id);
        }
        await Fixture.SetMessageDatesInReverseAsync(ticket.Id, ids.ToArray());

        using var list = await ownerClient.GetAsync(path, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var messages = (await list.Content.ReadFromJsonAsync<MessageDto[]>(TestCancellation))!;
        Assert.Equal(ids.OrderBy(id => id), messages.Select(message => message.Id));
        Assert.Single(messages.Select(message => message.CreatedAt).Distinct());
        Assert.Equal(new[] { owner.Id, agent.Id, owner.Id }, messages.Select(message => message.AuthorId));
    }
}
