using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Notifications.Models;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.SignalRTestSupport;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Tickets.Lifecycle;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class TicketLifecycleTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Failed_claim_notification_rolls_back_assignment_without_publishing_and_can_be_retried()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);

        await using var ownerHub = fixture.HubFor(ownerClient);
        await using var agentHub = fixture.HubFor(agentClient);
        var ownerUpdates = Channel.CreateUnbounded<TicketDto>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        var agentUpdates = Channel.CreateUnbounded<TicketDto>();
        var agentRemovals = Channel.CreateUnbounded<long>();
        using var ownerUpdateSubscription = ownerHub.On<TicketDto>("TicketUpdated", item => ownerUpdates.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var agentUpdateSubscription = agentHub.On<TicketDto>("TicketUpdated", item => agentUpdates.Writer.TryWrite(item));
        using var agentRemovalSubscription = agentHub.On<long>("TicketRemoved", item => agentRemovals.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(), agentHub.StartAsync());

        await fixture.RejectTicketLifecycleNotificationsAsync(true);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null));
            Assert.Equal(((long?)null, "Open", 0), await fixture.AssignmentStateAsync(ticket.Id));

            // Invocation responses drain earlier messages before the absence checks.
            await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L), agentHub.InvokeAsync("LeaveTicket", 0L));
            Assert.False(ownerUpdates.Reader.TryRead(out _));
            Assert.False(ownerNotifications.Reader.TryRead(out _));
            Assert.False(agentUpdates.Reader.TryRead(out _));
            Assert.False(agentRemovals.Reader.TryRead(out _));
        }
        finally
        {
            await fixture.RejectTicketLifecycleNotificationsAsync(false);
        }

        using var retry = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var claimed = await retry.Content.ReadFromJsonAsync<TicketDto>();
        Assert.NotNull(claimed);
        Assert.Equal((agent.Id, "InProgress", 1), await fixture.AssignmentStateAsync(ticket.Id));
        Assert.Equal(ticket.Id, await ReceiveAsync(agentRemovals));
        Assert.Equal(claimed, await ReceiveAsync(agentUpdates));
        Assert.Equal(claimed, await ReceiveAsync(ownerUpdates));
        var notification = await ReceiveAsync(ownerNotifications);
        Assert.Equal(ticket.Id, notification.TicketId);
        Assert.Equal("Test Agent picked up your ticket.", notification.Message);
    }

    [Fact]
    public async Task Failed_resolution_notification_rolls_back_status_without_publishing_and_can_be_retried()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        await using var ownerHub = fixture.HubFor(ownerClient);
        await using var agentHub = fixture.HubFor(agentClient);
        var ownerUpdates = Channel.CreateUnbounded<TicketDto>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        var agentUpdates = Channel.CreateUnbounded<TicketDto>();
        using var ownerUpdateSubscription = ownerHub.On<TicketDto>("TicketUpdated", item => ownerUpdates.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var agentUpdateSubscription = agentHub.On<TicketDto>("TicketUpdated", item => agentUpdates.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(), agentHub.StartAsync());
        await Task.WhenAll(ownerHub.InvokeAsync("JoinTicket", ticket.Id), agentHub.InvokeAsync("JoinTicket", ticket.Id));

        await fixture.RejectTicketLifecycleNotificationsAsync(true);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }));
            Assert.Equal((agent.Id, "InProgress", 1), await fixture.AssignmentStateAsync(ticket.Id));

            await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L), agentHub.InvokeAsync("LeaveTicket", 0L));
            Assert.False(ownerUpdates.Reader.TryRead(out _));
            Assert.False(ownerNotifications.Reader.TryRead(out _));
            Assert.False(agentUpdates.Reader.TryRead(out _));
        }
        finally
        {
            await fixture.RejectTicketLifecycleNotificationsAsync(false);
        }

        using var retry = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var resolved = await retry.Content.ReadFromJsonAsync<TicketDto>();
        Assert.NotNull(resolved);
        Assert.Equal((agent.Id, "Resolved", 2), await fixture.AssignmentStateAsync(ticket.Id));
        Assert.Equal(resolved, await ReceiveAsync(agentUpdates));
        Assert.Equal(resolved, await ReceiveAsync(ownerUpdates));
        Assert.Equal(resolved, await ReceiveAsync(ownerUpdates));
        var notification = await ReceiveAsync(ownerNotifications);
        Assert.Equal(ticket.Id, notification.TicketId);
        Assert.Equal("Your ticket has been resolved.", notification.Message);
    }
}
