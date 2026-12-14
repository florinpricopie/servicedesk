using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.SignalRTestSupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Chat.Send;

public sealed class SendMessageTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Conversation_errors_keep_existence_access_status_and_validation_precedence()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var outsider = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var outsiderClient = await Fixture.ClientForAsync(outsider);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        var path = $"/api/tickets/{ticket.Id}/messages";

        using var missingGet = await outsiderClient.GetAsync($"/api/tickets/{long.MaxValue}/messages", TestCancellation);
        using var missingPost = await outsiderClient.PostAsJsonAsync($"/api/tickets/{long.MaxValue}/messages", new { content = "" }, TestCancellation);
        using var ownerBeforeClaim = await ownerClient.PostAsJsonAsync(path, new { content = "" }, TestCancellation);
        Assert.Equal(HttpStatusCode.NotFound, missingGet.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingPost.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerBeforeClaim.StatusCode);

        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var outsiderInvalid = await outsiderClient.PostAsJsonAsync(path, new { content = "" }, TestCancellation);
        using var ownerInvalid = await ownerClient.PostAsJsonAsync(path, new { content = "  " }, TestCancellation);
        using var tooLong = await ownerClient.PostAsJsonAsync(path, new { content = new string('x', 2001) }, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderInvalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ownerInvalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        using (var validationBody = JsonDocument.Parse(await ownerInvalid.Content.ReadAsStringAsync(TestCancellation)))
            Assert.Equal("Message must contain 1–2000 characters.", validationBody.RootElement.GetProperty("errors").GetProperty("content")[0].GetString());
        using var messages = await ownerClient.GetAsync(path, TestCancellation);
        Assert.Empty((await messages.Content.ReadFromJsonAsync<MessageDto[]>(TestCancellation))!);

        using var resolve = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        using var outsiderAfterResolve = await outsiderClient.PostAsJsonAsync(path, new { content = "" }, TestCancellation);
        using var ownerAfterResolve = await ownerClient.PostAsJsonAsync(path, new { content = "" }, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderAfterResolve.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, ownerAfterResolve.StatusCode);
        Assert.Equal("Resolved tickets cannot receive new messages.", (await ownerAfterResolve.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);
    }

    [Fact]
    public async Task Failed_chat_notification_rolls_back_its_message()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        var path = $"/api/tickets/{ticket.Id}/messages";

        await using var ownerHub = Fixture.HubFor(ownerClient);
        await using var agentHub = Fixture.HubFor(agentClient);
        var ownerMessages = Channel.CreateUnbounded<MessageDto>();
        var agentMessages = Channel.CreateUnbounded<MessageDto>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        var agentNotifications = Channel.CreateUnbounded<NotificationDto>();
        using var ownerMessageSubscription = ownerHub.On<MessageDto>("MessageCreated", item => ownerMessages.Writer.TryWrite(item));
        using var agentMessageSubscription = agentHub.On<MessageDto>("MessageCreated", item => agentMessages.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var agentNotificationSubscription = agentHub.On<NotificationDto>("NotificationCreated", item => agentNotifications.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(TestCancellation), agentHub.StartAsync(TestCancellation));
        await Task.WhenAll(ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation), agentHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation));

        await Fixture.RejectChatNotificationsAsync(true);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => ownerClient.PostAsJsonAsync(path, new { content = "A failed message" }, TestCancellation));
            // Invocation responses drain any earlier messages for each connection.
            await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), agentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
            Assert.False(ownerMessages.Reader.TryRead(out _));
            Assert.False(agentMessages.Reader.TryRead(out _));
            Assert.False(ownerNotifications.Reader.TryRead(out _));
            Assert.False(agentNotifications.Reader.TryRead(out _));
        }
        finally
        {
            await Fixture.RejectChatNotificationsAsync(false);
        }

        using var messages = await agentClient.GetAsync(path, TestCancellation);
        using var notifications = await agentClient.GetAsync("/api/notifications", TestCancellation);
        Assert.Empty((await messages.Content.ReadFromJsonAsync<MessageDto[]>(TestCancellation))!);
        Assert.Empty((await notifications.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!);

        using var saved = await ownerClient.PostAsJsonAsync(path, new { content = "A successful message" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var sent = await saved.Content.ReadFromJsonAsync<MessageDto>(TestCancellation);
        Assert.NotNull(sent);
        Assert.Equal(sent, await ReceiveAsync(ownerMessages));
        Assert.Equal(sent, await ReceiveAsync(agentMessages));
        var deliveredNotification = await ReceiveAsync(agentNotifications);
        Assert.Equal(ticket.Id, deliveredNotification.TicketId);
        Assert.Equal("You have a new message on your ticket.", deliveredNotification.Message);
        await ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation);
        Assert.False(ownerNotifications.Reader.TryRead(out _));
        using var savedMessages = await agentClient.GetAsync(path, TestCancellation);
        using var savedNotifications = await agentClient.GetAsync("/api/notifications", TestCancellation);
        Assert.Single((await savedMessages.Content.ReadFromJsonAsync<MessageDto[]>(TestCancellation))!);
        Assert.Single((await savedNotifications.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!);
    }
}
