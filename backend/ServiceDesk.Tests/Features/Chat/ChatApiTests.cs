using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Notifications.Models;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.SignalRTestSupport;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Chat;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class ChatApiTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Conversation_is_limited_to_participants_and_closes_to_new_messages_after_resolution()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var otherClient = await fixture.CreateUserAsync("Client");
        var assignedAgent = await fixture.CreateUserAsync("Agent");
        var otherAgent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var outsiderClient = await fixture.ClientForAsync(otherClient);
        using var agentClient = await fixture.ClientForAsync(assignedAgent);
        using var otherAgentClient = await fixture.ClientForAsync(otherAgent);
        var ticket = await CreateTicketAsync(ownerClient);
        var messagesPath = $"/api/tickets/{ticket.Id}/messages";

        using var ownerBeforeClaim = await ownerClient.GetAsync(messagesPath);
        using var agentBeforeClaim = await agentClient.GetAsync(messagesPath);
        Assert.Equal(HttpStatusCode.Forbidden, ownerBeforeClaim.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, agentBeforeClaim.StatusCode);

        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var message = await ownerClient.PostAsJsonAsync(messagesPath, new { content = "  Please check this issue.  " });
        Assert.Equal(HttpStatusCode.OK, message.StatusCode);
        var sent = await message.Content.ReadFromJsonAsync<MessageDto>();
        Assert.Equal("Please check this issue.", sent?.Content);
        Assert.Equal(owner.Id, sent?.AuthorId);

        using var agentMessages = await agentClient.GetAsync(messagesPath);
        Assert.Equal(HttpStatusCode.OK, agentMessages.StatusCode);
        var received = await agentMessages.Content.ReadFromJsonAsync<MessageDto[]>();
        Assert.Single(received!);
        Assert.Equal(sent!.Id, received![0].Id);
        using var outsiderRead = await outsiderClient.GetAsync(messagesPath);
        using var outsiderSend = await outsiderClient.PostAsJsonAsync(messagesPath, new { content = "Denied" });
        using var unassignedRead = await otherAgentClient.GetAsync(messagesPath);
        using var unassignedSend = await otherAgentClient.PostAsJsonAsync(messagesPath, new { content = "Denied" });
        Assert.Equal(HttpStatusCode.Forbidden, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderSend.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unassignedRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unassignedSend.StatusCode);

        using var ownerNotifications = await ownerClient.GetAsync("/api/notifications");
        using var agentNotifications = await agentClient.GetAsync("/api/notifications");
        var ownerItems = await ownerNotifications.Content.ReadFromJsonAsync<NotificationDto[]>();
        var agentItems = await agentNotifications.Content.ReadFromJsonAsync<NotificationDto[]>();
        Assert.Single(ownerItems!);
        Assert.Single(agentItems!);
        Assert.Equal(ticket.Id, ownerItems![0].TicketId);
        Assert.Equal(ticket.Id, agentItems![0].TicketId);
        using var outsiderCannotMarkRead = await outsiderClient.PostAsync($"/api/notifications/{ownerItems[0].Id}/read", null);
        using var ownerMarksRead = await ownerClient.PostAsync($"/api/notifications/{ownerItems[0].Id}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, outsiderCannotMarkRead.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, ownerMarksRead.StatusCode);

        using var resolve = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        Assert.Equal("Resolved", (await resolve.Content.ReadFromJsonAsync<TicketDto>())?.Status);
        using var readAfterResolution = await ownerClient.GetAsync(messagesPath);
        using var sendAfterResolution = await ownerClient.PostAsJsonAsync(messagesPath, new { content = "Too late" });
        Assert.Equal(HttpStatusCode.OK, readAfterResolution.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, sendAfterResolution.StatusCode);
    }

    [Fact]
    public async Task Conversation_errors_keep_existence_access_status_and_validation_precedence()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var outsider = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var outsiderClient = await fixture.ClientForAsync(outsider);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        var path = $"/api/tickets/{ticket.Id}/messages";

        using var missingGet = await outsiderClient.GetAsync($"/api/tickets/{long.MaxValue}/messages");
        using var missingPost = await outsiderClient.PostAsJsonAsync($"/api/tickets/{long.MaxValue}/messages", new { content = "" });
        using var ownerBeforeClaim = await ownerClient.PostAsJsonAsync(path, new { content = "" });
        Assert.Equal(HttpStatusCode.NotFound, missingGet.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingPost.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerBeforeClaim.StatusCode);

        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var outsiderInvalid = await outsiderClient.PostAsJsonAsync(path, new { content = "" });
        using var ownerInvalid = await ownerClient.PostAsJsonAsync(path, new { content = "  " });
        using var tooLong = await ownerClient.PostAsJsonAsync(path, new { content = new string('x', 2001) });
        Assert.Equal(HttpStatusCode.Forbidden, outsiderInvalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ownerInvalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        using (var validationBody = JsonDocument.Parse(await ownerInvalid.Content.ReadAsStringAsync()))
            Assert.Equal("Message must contain 1–2000 characters.", validationBody.RootElement.GetProperty("errors").GetProperty("content")[0].GetString());
        using var messages = await ownerClient.GetAsync(path);
        Assert.Empty((await messages.Content.ReadFromJsonAsync<MessageDto[]>())!);

        using var resolve = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        using var outsiderAfterResolve = await outsiderClient.PostAsJsonAsync(path, new { content = "" });
        using var ownerAfterResolve = await ownerClient.PostAsJsonAsync(path, new { content = "" });
        Assert.Equal(HttpStatusCode.Forbidden, outsiderAfterResolve.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, ownerAfterResolve.StatusCode);
        Assert.Equal("Resolved tickets cannot receive new messages.", (await ownerAfterResolve.Content.ReadFromJsonAsync<ErrorResponse>())?.Message);
    }

    [Fact]
    public async Task Failed_chat_notification_rolls_back_its_message()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        var path = $"/api/tickets/{ticket.Id}/messages";

        await using var ownerHub = fixture.HubFor(ownerClient);
        await using var agentHub = fixture.HubFor(agentClient);
        var ownerMessages = Channel.CreateUnbounded<MessageDto>();
        var agentMessages = Channel.CreateUnbounded<MessageDto>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        var agentNotifications = Channel.CreateUnbounded<NotificationDto>();
        using var ownerMessageSubscription = ownerHub.On<MessageDto>("MessageCreated", item => ownerMessages.Writer.TryWrite(item));
        using var agentMessageSubscription = agentHub.On<MessageDto>("MessageCreated", item => agentMessages.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var agentNotificationSubscription = agentHub.On<NotificationDto>("NotificationCreated", item => agentNotifications.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(), agentHub.StartAsync());
        await Task.WhenAll(ownerHub.InvokeAsync("JoinTicket", ticket.Id), agentHub.InvokeAsync("JoinTicket", ticket.Id));

        await fixture.RejectChatNotificationsAsync(true);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => ownerClient.PostAsJsonAsync(path, new { content = "A failed message" }));
            // Invocation responses drain any earlier messages for each connection.
            await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L), agentHub.InvokeAsync("LeaveTicket", 0L));
            Assert.False(ownerMessages.Reader.TryRead(out _));
            Assert.False(agentMessages.Reader.TryRead(out _));
            Assert.False(ownerNotifications.Reader.TryRead(out _));
            Assert.False(agentNotifications.Reader.TryRead(out _));
        }
        finally
        {
            await fixture.RejectChatNotificationsAsync(false);
        }

        using var messages = await agentClient.GetAsync(path);
        using var notifications = await agentClient.GetAsync("/api/notifications");
        Assert.Empty((await messages.Content.ReadFromJsonAsync<MessageDto[]>())!);
        Assert.Empty((await notifications.Content.ReadFromJsonAsync<NotificationDto[]>())!);

        using var saved = await ownerClient.PostAsJsonAsync(path, new { content = "A successful message" });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var sent = await saved.Content.ReadFromJsonAsync<MessageDto>();
        Assert.NotNull(sent);
        Assert.Equal(sent, await ReceiveAsync(ownerMessages));
        Assert.Equal(sent, await ReceiveAsync(agentMessages));
        var deliveredNotification = await ReceiveAsync(agentNotifications);
        Assert.Equal(ticket.Id, deliveredNotification.TicketId);
        Assert.Equal("You have a new message on your ticket.", deliveredNotification.Message);
        await ownerHub.InvokeAsync("LeaveTicket", 0L);
        Assert.False(ownerNotifications.Reader.TryRead(out _));
        using var savedMessages = await agentClient.GetAsync(path);
        using var savedNotifications = await agentClient.GetAsync("/api/notifications");
        Assert.Single((await savedMessages.Content.ReadFromJsonAsync<MessageDto[]>())!);
        Assert.Single((await savedNotifications.Content.ReadFromJsonAsync<NotificationDto[]>())!);
    }

    [Fact]
    public async Task Messages_with_equal_timestamps_are_returned_by_id()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        var path = $"/api/tickets/{ticket.Id}/messages";
        var ids = new List<long>();
        foreach (var (client, content) in new[] { (ownerClient, "First"), (agentClient, "Second"), (ownerClient, "Third") })
        {
            using var response = await client.PostAsJsonAsync(path, new { content });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            ids.Add((await response.Content.ReadFromJsonAsync<MessageDto>())!.Id);
        }
        await fixture.SetMessageDatesInReverseAsync(ticket.Id, ids.ToArray());

        using var list = await ownerClient.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var messages = (await list.Content.ReadFromJsonAsync<MessageDto[]>())!;
        Assert.Equal(ids.OrderBy(id => id), messages.Select(message => message.Id));
        Assert.Single(messages.Select(message => message.CreatedAt).Distinct());
        Assert.Equal(new[] { owner.Id, agent.Id, owner.Id }, messages.Select(message => message.AuthorId));
    }
}
