using System.Net.Http.Json;
using System.Net;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.SignalR;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.SignalRTestSupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Realtime;

public sealed class SignalRTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task SignalR_ticket_group_only_accepts_participants_and_delivers_messages()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var outsider = await Fixture.CreateUserAsync("Client");
        var assignedAgent = await Fixture.CreateUserAsync("Agent");
        var otherAgent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var outsiderClient = await Fixture.ClientForAsync(outsider);
        using var agentClient = await Fixture.ClientForAsync(assignedAgent);
        using var otherAgentClient = await Fixture.ClientForAsync(otherAgent);
        var ticket = await CreateTicketAsync(ownerClient);

        await using var ownerHub = Fixture.HubFor(ownerClient);
        await using var agentHub = Fixture.HubFor(agentClient);
        await using var outsiderHub = Fixture.HubFor(outsiderClient);
        await using var otherAgentHub = Fixture.HubFor(otherAgentClient);
        await Task.WhenAll(ownerHub.StartAsync(TestCancellation), agentHub.StartAsync(TestCancellation), outsiderHub.StartAsync(TestCancellation), otherAgentHub.StartAsync(TestCancellation));

        await Assert.ThrowsAsync<HubException>(() => ownerHub.InvokeAsync("JoinTicket", long.MaxValue, TestCancellation));
        await Assert.ThrowsAsync<HubException>(() => ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation));
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        await ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation);
        await agentHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation);
        await Assert.ThrowsAsync<HubException>(() => outsiderHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation));
        await Assert.ThrowsAsync<HubException>(() => otherAgentHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation));

        var ownerReceived = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var agentReceived = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var agentNotified = new TaskCompletionSource<NotificationDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var outsiderMessages = Channel.CreateUnbounded<MessageDto>();
        var otherAgentMessages = Channel.CreateUnbounded<MessageDto>();
        var outsiderNotifications = Channel.CreateUnbounded<NotificationDto>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        using var ownerSubscription = ownerHub.On<MessageDto>("MessageCreated", message => ownerReceived.TrySetResult(message));
        using var agentSubscription = agentHub.On<MessageDto>("MessageCreated", message => agentReceived.TrySetResult(message));
        using var agentNotificationSubscription = agentHub.On<NotificationDto>("NotificationCreated", item => agentNotified.TrySetResult(item));
        using var outsiderSubscription = outsiderHub.On<MessageDto>("MessageCreated", message => outsiderMessages.Writer.TryWrite(message));
        using var otherAgentSubscription = otherAgentHub.On<MessageDto>("MessageCreated", message => otherAgentMessages.Writer.TryWrite(message));
        using var outsiderNotificationSubscription = outsiderHub.On<NotificationDto>("NotificationCreated", item => outsiderNotifications.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var response = await ownerClient.PostAsJsonAsync($"/api/tickets/{ticket.Id}/messages", new { content = "Live update" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var delivered = await Task.WhenAll(ownerReceived.Task, agentReceived.Task).WaitAsync(TimeSpan.FromSeconds(10), TestCancellation);
        Assert.All(delivered, message => Assert.Equal("Live update", message.Content));
        Assert.Equal(delivered[0].Id, delivered[1].Id);
        var notification = await agentNotified.Task.WaitAsync(TimeSpan.FromSeconds(10), TestCancellation);
        Assert.Equal(ticket.Id, notification.TicketId);
        Assert.Equal("You have a new message on your ticket.", notification.Message);
        // Invocation responses drain earlier messages for each connection.
        await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), outsiderHub.InvokeAsync("LeaveTicket", 0L, TestCancellation),
            agentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), otherAgentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
        Assert.False(outsiderMessages.Reader.TryRead(out _));
        Assert.False(otherAgentMessages.Reader.TryRead(out _));
        Assert.False(outsiderNotifications.Reader.TryRead(out _));
        Assert.False(ownerNotifications.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Leaving_and_rejoining_a_ticket_group_controls_message_delivery()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        await using var ownerHub = Fixture.HubFor(ownerClient);
        await using var agentHub = Fixture.HubFor(agentClient);
        var ownerMessages = Channel.CreateUnbounded<MessageDto>();
        var agentMessages = Channel.CreateUnbounded<MessageDto>();
        using var ownerSubscription = ownerHub.On<MessageDto>("MessageCreated", item => ownerMessages.Writer.TryWrite(item));
        using var agentSubscription = agentHub.On<MessageDto>("MessageCreated", item => agentMessages.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(TestCancellation), agentHub.StartAsync(TestCancellation));
        await ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation);
        await agentHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation);
        await ownerHub.InvokeAsync("LeaveTicket", ticket.Id, TestCancellation);

        var path = $"/api/tickets/{ticket.Id}/messages";
        using var first = await agentClient.PostAsJsonAsync(path, new { content = "While left" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("While left", (await ReceiveAsync(agentMessages)).Content);
        await ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation);
        Assert.False(ownerMessages.Reader.TryRead(out _));

        await ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation);
        await ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation);
        using var second = await agentClient.PostAsJsonAsync(path, new { content = "After joining again" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var receivedByOwner = await ReceiveAsync(ownerMessages);
        var receivedByAgent = await ReceiveAsync(agentMessages);
        Assert.Equal("After joining again", receivedByOwner.Content);
        Assert.Equal(receivedByOwner.Id, receivedByAgent.Id);
        await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), agentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
        Assert.False(ownerMessages.Reader.TryRead(out _));
        Assert.False(agentMessages.Reader.TryRead(out _));

        using var resolve = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        await ownerHub.InvokeAsync("LeaveTicket", ticket.Id, TestCancellation);
        // Resolution closes sending, but the authorized conversation remains readable.
        await ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation);
    }

    [Fact]
    public async Task Ticket_lifecycle_events_reach_the_intended_groups()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var outsider = await Fixture.CreateUserAsync("Client");
        var assignedAgent = await Fixture.CreateUserAsync("Agent");
        var otherAgent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var outsiderClient = await Fixture.ClientForAsync(outsider);
        using var agentClient = await Fixture.ClientForAsync(assignedAgent);
        using var otherAgentClient = await Fixture.ClientForAsync(otherAgent);
        await using var ownerHub = Fixture.HubFor(ownerClient);
        await using var outsiderHub = Fixture.HubFor(outsiderClient);
        await using var agentHub = Fixture.HubFor(agentClient);
        await using var otherAgentHub = Fixture.HubFor(otherAgentClient);

        var ownerUpdates = Channel.CreateUnbounded<TicketDto>();
        var ownerRemovals = Channel.CreateUnbounded<long>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        var outsiderUpdates = Channel.CreateUnbounded<TicketDto>();
        var outsiderRemovals = Channel.CreateUnbounded<long>();
        var outsiderNotifications = Channel.CreateUnbounded<NotificationDto>();
        var agentUpdates = Channel.CreateUnbounded<TicketDto>();
        var agentRemovals = Channel.CreateUnbounded<long>();
        var agentNotifications = Channel.CreateUnbounded<NotificationDto>();
        var otherAgentUpdates = Channel.CreateUnbounded<TicketDto>();
        var otherAgentRemovals = Channel.CreateUnbounded<long>();
        var otherAgentNotifications = Channel.CreateUnbounded<NotificationDto>();
        using var ownerUpdateSubscription = ownerHub.On<TicketDto>("TicketUpdated", item => ownerUpdates.Writer.TryWrite(item));
        using var ownerRemovalSubscription = ownerHub.On<long>("TicketRemoved", item => ownerRemovals.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var outsiderUpdateSubscription = outsiderHub.On<TicketDto>("TicketUpdated", item => outsiderUpdates.Writer.TryWrite(item));
        using var outsiderRemovalSubscription = outsiderHub.On<long>("TicketRemoved", item => outsiderRemovals.Writer.TryWrite(item));
        using var outsiderNotificationSubscription = outsiderHub.On<NotificationDto>("NotificationCreated", item => outsiderNotifications.Writer.TryWrite(item));
        using var agentUpdateSubscription = agentHub.On<TicketDto>("TicketUpdated", item => agentUpdates.Writer.TryWrite(item));
        using var agentRemovalSubscription = agentHub.On<long>("TicketRemoved", item => agentRemovals.Writer.TryWrite(item));
        using var agentNotificationSubscription = agentHub.On<NotificationDto>("NotificationCreated", item => agentNotifications.Writer.TryWrite(item));
        using var otherAgentUpdateSubscription = otherAgentHub.On<TicketDto>("TicketUpdated", item => otherAgentUpdates.Writer.TryWrite(item));
        using var otherAgentRemovalSubscription = otherAgentHub.On<long>("TicketRemoved", item => otherAgentRemovals.Writer.TryWrite(item));
        using var otherAgentNotificationSubscription = otherAgentHub.On<NotificationDto>("NotificationCreated", item => otherAgentNotifications.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(TestCancellation), outsiderHub.StartAsync(TestCancellation), agentHub.StartAsync(TestCancellation), otherAgentHub.StartAsync(TestCancellation));

        var created = await CreateTicketAsync(ownerClient);
        Assert.Equal(created, await ReceiveAsync(agentUpdates));
        Assert.Equal(created, await ReceiveAsync(otherAgentUpdates));
        using var claim = await agentClient.PostAsync($"/api/tickets/{created.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        var claimed = await claim.Content.ReadFromJsonAsync<TicketDto>(TestCancellation);
        Assert.NotNull(claimed);
        Assert.Equal(assignedAgent.Id, claimed.AssignedToId);
        Assert.Equal("InProgress", claimed.Status);
        Assert.Equal(created.Id, await ReceiveAsync(agentRemovals));
        Assert.Equal(created.Id, await ReceiveAsync(otherAgentRemovals));
        Assert.Equal(claimed, await ReceiveAsync(agentUpdates));
        Assert.Equal(claimed, await ReceiveAsync(ownerUpdates));
        var notification = await ReceiveAsync(ownerNotifications);
        Assert.Equal(created.Id, notification.TicketId);
        Assert.Equal("Test Agent picked up your ticket.", notification.Message);
        using var ownerNotificationResponse = await ownerClient.GetAsync("/api/notifications", TestCancellation);
        var savedNotification = Assert.Single((await ownerNotificationResponse.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!);
        Assert.Equal(notification.Id, savedNotification.Id);
        Assert.Equal(notification.TicketId, savedNotification.TicketId);
        Assert.Equal(notification.Message, savedNotification.Message);
        Assert.Equal(notification.ReadAt, savedNotification.ReadAt);
        // PostgreSQL stores microseconds; the just-emitted .NET value may still
        // carry its sub-microsecond ticks before it is reloaded from the DB.
        Assert.InRange((notification.CreatedAt - savedNotification.CreatedAt).Duration(), TimeSpan.Zero, TimeSpan.FromTicks(9));

        // A response to each subsequent invocation drains earlier messages for
        // that connection before the absence checks below.
        await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), outsiderHub.InvokeAsync("LeaveTicket", 0L, TestCancellation),
            agentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), otherAgentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
        Assert.False(ownerRemovals.Reader.TryRead(out _));
        Assert.False(ownerUpdates.Reader.TryRead(out _));
        Assert.False(ownerNotifications.Reader.TryRead(out _));
        Assert.False(agentUpdates.Reader.TryRead(out _));
        Assert.False(agentRemovals.Reader.TryRead(out _));
        Assert.False(agentNotifications.Reader.TryRead(out _));
        Assert.False(otherAgentUpdates.Reader.TryRead(out _));
        Assert.False(otherAgentRemovals.Reader.TryRead(out _));
        Assert.False(otherAgentNotifications.Reader.TryRead(out _));
        Assert.False(outsiderUpdates.Reader.TryRead(out _));
        Assert.False(outsiderRemovals.Reader.TryRead(out _));
        Assert.False(outsiderNotifications.Reader.TryRead(out _));

        await ownerHub.InvokeAsync("JoinTicket", created.Id, TestCancellation);
        await agentHub.InvokeAsync("JoinTicket", created.Id, TestCancellation);
        using var resolution = await agentClient.PatchAsJsonAsync($"/api/tickets/{created.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolution.StatusCode);
        var resolved = await resolution.Content.ReadFromJsonAsync<TicketDto>(TestCancellation);
        Assert.NotNull(resolved);
        Assert.Equal("Resolved", resolved.Status);
        Assert.Equal(resolved, await ReceiveAsync(agentUpdates));
        // The client belongs to both the ticket group and its user group, so
        // the current contract delivers the same update twice on resolution.
        Assert.Equal(resolved, await ReceiveAsync(ownerUpdates));
        Assert.Equal(resolved, await ReceiveAsync(ownerUpdates));
        var resolveNotification = await ReceiveAsync(ownerNotifications);
        Assert.Equal(created.Id, resolveNotification.TicketId);
        Assert.Equal("Your ticket has been resolved.", resolveNotification.Message);
        await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", created.Id, TestCancellation), outsiderHub.InvokeAsync("LeaveTicket", 0L, TestCancellation),
            agentHub.InvokeAsync("LeaveTicket", created.Id, TestCancellation), otherAgentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
        Assert.False(ownerUpdates.Reader.TryRead(out _));
        Assert.False(ownerNotifications.Reader.TryRead(out _));
        Assert.False(agentUpdates.Reader.TryRead(out _));
        Assert.False(otherAgentUpdates.Reader.TryRead(out _));
        Assert.False(outsiderUpdates.Reader.TryRead(out _));
        Assert.False(outsiderNotifications.Reader.TryRead(out _));
    }
}
