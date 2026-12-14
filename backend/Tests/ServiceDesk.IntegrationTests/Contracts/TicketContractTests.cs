using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.SignalRTestSupport;
using static ServiceDesk.IntegrationTests.Contracts.JsonContract;

namespace ServiceDesk.IntegrationTests.Contracts;

public sealed class TicketContractTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Ticket_lifecycle_has_the_same_wire_representation_over_http_and_signalr()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var client = await Fixture.ClientForAsync(owner);
        using var staff = await Fixture.ClientForAsync(agent);
        await using var hub = Fixture.HubFor(staff);
        var updates = Listen(hub, "TicketUpdated");
        var removals = Listen(hub, "TicketRemoved");
        var messages = Listen(hub, "MessageCreated");
        var notifications = Listen(hub, "NotificationCreated");
        await hub.StartAsync(TestCancellation);

        using var created = await client.PostAsJsonAsync("/api/tickets", TicketApiSupport.TicketRequest, TestCancellation);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ticket = await ReadTicket(created, updates, 1, "Open");
        var id = ticket.GetProperty("id").GetInt64();
        Assert.Equal(owner.Id, ticket.GetProperty("createdById").GetInt64());
        Assert.Equal(JsonValueKind.Null, ticket.GetProperty("assignedToId").ValueKind);
        Assert.Equal($"/api/tickets/{id}", created.Headers.Location?.OriginalString);

        using var claim = await staff.PostAsync($"/api/tickets/{id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.Equal(id, (await ReceiveAsync(removals)).GetInt64());
        var assigned = await ReadTicket(claim, updates, 2, "InProgress");
        Assert.Equal(agent.Id, assigned.GetProperty("assignedToId").GetInt64());

        await hub.InvokeAsync("JoinTicket", id, TestCancellation);
        using var sent = await client.PostAsJsonAsync($"/api/tickets/{id}/messages", new { content = "Hello" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var message = await sent.Content.ReadFromJsonAsync<JsonElement>(TestCancellation);
        Fields(message, "id", "ticketId", "authorId", "authorName", "content", "createdAt");
        Assert.Equal("Hello", message.GetProperty("content").GetString());
        Assert.Equal(owner.Id, message.GetProperty("authorId").GetInt64());
        Assert.True(JsonElement.DeepEquals(message, await ReceiveAsync(messages)));

        var notice = await ReceiveAsync(notifications);
        Fields(notice, "id", "ticketId", "message", "createdAt", "readAt");
        Assert.Equal(id, notice.GetProperty("ticketId").GetInt64());
        Assert.Equal(JsonValueKind.Null, notice.GetProperty("readAt").ValueKind);
        var noticeId = notice.GetProperty("id").GetInt64();
        using var read = await staff.PostAsync($"/api/notifications/{noticeId}/read", null, TestCancellation);
        Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);

        using var resolved = await staff.PatchAsJsonAsync($"/api/tickets/{id}/status", new { statusId = 3 }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        await ReadTicket(resolved, updates, 3, "Resolved");

        using var conflict = await client.PostAsJsonAsync($"/api/tickets/{id}/messages", new { content = "Late" }, TestCancellation);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var error = await conflict.Content.ReadFromJsonAsync<JsonElement>(TestCancellation);
        Fields(error, "message");
        Assert.Equal("Resolved tickets cannot receive new messages.", error.GetProperty("message").GetString());

        await using var ownerHub = Fixture.HubFor(client);
        var ownerUpdates = Listen(ownerHub, "TicketUpdated");
        var ownerNotifications = Listen(ownerHub, "NotificationCreated");
        await ownerHub.StartAsync(TestCancellation);

        using var reopened = await staff.PostAsync($"/api/tickets/{id}/reopen", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        var reopenedTicket = await ReadTicket(reopened, updates, 2, "InProgress");
        Assert.True(JsonElement.DeepEquals(assigned, reopenedTicket));
        Assert.True(JsonElement.DeepEquals(reopenedTicket, await ReceiveAsync(ownerUpdates)));
        Assert.Equal("Your ticket has been reopened.", (await ReceiveAsync(ownerNotifications)).GetProperty("message").GetString());

        using var followUp = await staff.PostAsJsonAsync($"/api/tickets/{id}/messages", new { content = "Follow-up after reopening" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, followUp.StatusCode);

        using var cancelled = await client.PostAsync($"/api/tickets/{id}/cancel", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var cancelledTicket = await ReadTicket(cancelled, updates, 4, "Cancelled");
        Assert.Equal(owner.Id, cancelledTicket.GetProperty("createdById").GetInt64());
        Assert.Equal(agent.Id, cancelledTicket.GetProperty("assignedToId").GetInt64());
        Assert.True(JsonElement.DeepEquals(cancelledTicket, await ReceiveAsync(ownerUpdates)));
        Assert.Equal("The client cancelled your ticket.", (await ReceiveAsync(notifications)).GetProperty("message").GetString());

        foreach (var participant in new[] { client, staff })
        {
            var history = await participant.GetFromJsonAsync<JsonElement[]>($"/api/tickets/{id}/messages", TestCancellation);
            Assert.NotNull(history);
            Assert.Equal(new[] { "Hello", "Follow-up after reopening" },
                history.Select(item => item.GetProperty("content").GetString()));
            using var blocked = await participant.PostAsJsonAsync($"/api/tickets/{id}/messages", new { content = "After cancellation" }, TestCancellation);
            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            Assert.Equal("Cancelled tickets cannot receive new messages.",
                (await blocked.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);
        }

        Assert.Equal(HttpStatusCode.Conflict, (await staff.PostAsync($"/api/tickets/{id}/reopen", null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/tickets/{id}/cancel", null, TestCancellation)).StatusCode);
        Assert.Equal((2, 1), await Fixture.UserStateAsync(owner.Id));
    }

    private static Channel<JsonElement> Listen(HubConnection hub, string name)
    {
        var events = Channel.CreateUnbounded<JsonElement>();
        hub.On<JsonElement>(name, item => events.Writer.TryWrite(item));
        return events;
    }

    private static async Task<JsonElement> ReadTicket(HttpResponseMessage response, Channel<JsonElement> updates,
        int statusId, string code)
    {
        var http = await response.Content.ReadFromJsonAsync<JsonElement>();
        Fields(http, "id", "title", "description", "category", "priority", "statusId", "status", "createdAt",
            "createdById", "createdByName", "assignedToId", "assignedToName");
        Assert.Equal(statusId, http.GetProperty("statusId").GetInt32());
        Assert.Equal(code, http.GetProperty("status").GetString());
        var live = await ReceiveAsync(updates);
        Assert.True(JsonElement.DeepEquals(http, live), $"HTTP {http} differs from TicketUpdated {live}");
        return http;
    }
}
