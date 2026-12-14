using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using System.Threading.Channels;
using Xunit;
using static ServiceDesk.IntegrationTests.Features.Tickets.TicketConcurrencySupport;
using static ServiceDesk.IntegrationTests.Support.SignalRTestSupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Resolve;

public sealed class ResolveTicketTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Concurrent_resolutions_have_one_winner_and_create_one_resolution_notification()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var firstAgent = await Fixture.ClientForAsync(agent);
        using var secondAgent = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await firstAgent.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        await using var lockConnection = new NpgsqlConnection(Fixture.ConnectionString);
        await lockConnection.OpenAsync(TestCancellation);
        await using var transaction = await lockConnection.BeginTransactionAsync(TestCancellation);
        var blockerPid = await LockTicketAsync(lockConnection, transaction, ticket.Id);
        var first = firstAgent.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        var second = secondAgent.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        try
        {
            await WaitForBlockedTransactionsAsync(Fixture.ConnectionString, blockerPid, 2);
        }
        finally
        {
            await transaction.CommitAsync(TestCancellation);
        }

        using var firstResult = await first;
        using var secondResult = await second;
        Assert.Contains(HttpStatusCode.OK, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Contains(HttpStatusCode.Conflict, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Equal((agent.Id, "Resolved", 2), await Fixture.AssignmentStateAsync(ticket.Id));
    }

    [Fact]
    public async Task Failed_resolution_notification_rolls_back_status_without_publishing_and_can_be_retried()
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
        var ownerUpdates = Channel.CreateUnbounded<TicketDto>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        var agentUpdates = Channel.CreateUnbounded<TicketDto>();
        using var ownerUpdateSubscription = ownerHub.On<TicketDto>("TicketUpdated", item => ownerUpdates.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var agentUpdateSubscription = agentHub.On<TicketDto>("TicketUpdated", item => agentUpdates.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(TestCancellation), agentHub.StartAsync(TestCancellation));
        await Task.WhenAll(ownerHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation), agentHub.InvokeAsync("JoinTicket", ticket.Id, TestCancellation));

        await Fixture.RejectTicketLifecycleNotificationsAsync(true);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation));
            Assert.Equal((agent.Id, "InProgress", 1), await Fixture.AssignmentStateAsync(ticket.Id));

            await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), agentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
            Assert.False(ownerUpdates.Reader.TryRead(out _));
            Assert.False(ownerNotifications.Reader.TryRead(out _));
            Assert.False(agentUpdates.Reader.TryRead(out _));
        }
        finally
        {
            await Fixture.RejectTicketLifecycleNotificationsAsync(false);
        }

        using var retry = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var resolved = await retry.Content.ReadFromJsonAsync<TicketDto>(TestCancellation);
        Assert.NotNull(resolved);
        Assert.Equal((agent.Id, "Resolved", 2), await Fixture.AssignmentStateAsync(ticket.Id));
        Assert.Equal(resolved, await ReceiveAsync(agentUpdates));
        Assert.Equal(resolved, await ReceiveAsync(ownerUpdates));
        Assert.Equal(resolved, await ReceiveAsync(ownerUpdates));
        var notification = await ReceiveAsync(ownerNotifications);
        Assert.Equal(ticket.Id, notification.TicketId);
        Assert.Equal("Your ticket has been resolved.", notification.Message);
    }
}
