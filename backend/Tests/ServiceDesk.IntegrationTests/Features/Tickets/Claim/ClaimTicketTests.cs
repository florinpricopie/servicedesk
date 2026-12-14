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

namespace ServiceDesk.IntegrationTests.Features.Tickets.Claim;

public sealed class ClaimTicketTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Concurrent_claims_have_one_winner_and_create_one_notification()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var firstAgent = await Fixture.CreateUserAsync("Agent");
        var secondAgent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var firstClient = await Fixture.ClientForAsync(firstAgent);
        using var secondClient = await Fixture.ClientForAsync(secondAgent);
        var ticket = await CreateTicketAsync(ownerClient);

        // Hold this row until both application UPDATEs are actually waiting in
        // PostgreSQL, rather than merely starting two client tasks at once.
        await using var lockConnection = new NpgsqlConnection(Fixture.ConnectionString);
        await lockConnection.OpenAsync(TestCancellation);
        await using var transaction = await lockConnection.BeginTransactionAsync(TestCancellation);
        await using (var rowLock = new NpgsqlCommand("SELECT \"Id\" FROM \"Tickets\" WHERE \"Id\" = @id FOR UPDATE", lockConnection, transaction))
        {
            rowLock.Parameters.AddWithValue("id", ticket.Id);
            Assert.NotNull(await rowLock.ExecuteScalarAsync(TestCancellation));
        }
        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", lockConnection, transaction);
        var blockerPid = (int)(await pidCommand.ExecuteScalarAsync(TestCancellation))!;
        var firstClaim = firstClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        var secondClaim = secondClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        try
        {
            await WaitForBlockedTransactionsAsync(Fixture.ConnectionString, blockerPid, 2);
        }
        finally
        {
            await transaction.CommitAsync(TestCancellation);
        }
        using var firstResult = await firstClaim;
        using var secondResult = await secondClaim;

        Assert.Contains(HttpStatusCode.OK, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Contains(HttpStatusCode.Conflict, new[] { firstResult.StatusCode, secondResult.StatusCode });
        var expectedAgentId = firstResult.StatusCode == HttpStatusCode.OK ? firstAgent.Id : secondAgent.Id;
        var winningResponse = firstResult.StatusCode == HttpStatusCode.OK ? firstResult : secondResult;
        var claimedTicket = await winningResponse.Content.ReadFromJsonAsync<TicketDto>(TestCancellation);
        Assert.Equal(expectedAgentId, claimedTicket?.AssignedToId);
        Assert.Equal((expectedAgentId, "InProgress", 1), await Fixture.AssignmentStateAsync(ticket.Id));
    }

    [Fact]
    public async Task Failed_claim_notification_rolls_back_assignment_without_publishing_and_can_be_retried()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);

        await using var ownerHub = Fixture.HubFor(ownerClient);
        await using var agentHub = Fixture.HubFor(agentClient);
        var ownerUpdates = Channel.CreateUnbounded<TicketDto>();
        var ownerNotifications = Channel.CreateUnbounded<NotificationDto>();
        var agentUpdates = Channel.CreateUnbounded<TicketDto>();
        var agentRemovals = Channel.CreateUnbounded<long>();
        using var ownerUpdateSubscription = ownerHub.On<TicketDto>("TicketUpdated", item => ownerUpdates.Writer.TryWrite(item));
        using var ownerNotificationSubscription = ownerHub.On<NotificationDto>("NotificationCreated", item => ownerNotifications.Writer.TryWrite(item));
        using var agentUpdateSubscription = agentHub.On<TicketDto>("TicketUpdated", item => agentUpdates.Writer.TryWrite(item));
        using var agentRemovalSubscription = agentHub.On<long>("TicketRemoved", item => agentRemovals.Writer.TryWrite(item));
        await Task.WhenAll(ownerHub.StartAsync(TestCancellation), agentHub.StartAsync(TestCancellation));

        await Fixture.RejectTicketLifecycleNotificationsAsync(true);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation));
            Assert.Equal(((long?)null, "Open", 0), await Fixture.AssignmentStateAsync(ticket.Id));

            // Invocation responses drain earlier messages before the absence checks.
            await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), agentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
            Assert.False(ownerUpdates.Reader.TryRead(out _));
            Assert.False(ownerNotifications.Reader.TryRead(out _));
            Assert.False(agentUpdates.Reader.TryRead(out _));
            Assert.False(agentRemovals.Reader.TryRead(out _));
        }
        finally
        {
            await Fixture.RejectTicketLifecycleNotificationsAsync(false);
        }

        using var retry = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var claimed = await retry.Content.ReadFromJsonAsync<TicketDto>(TestCancellation);
        Assert.NotNull(claimed);
        Assert.Equal((agent.Id, "InProgress", 1), await Fixture.AssignmentStateAsync(ticket.Id));
        Assert.Equal(ticket.Id, await ReceiveAsync(agentRemovals));
        Assert.Equal(claimed, await ReceiveAsync(agentUpdates));
        Assert.Equal(claimed, await ReceiveAsync(ownerUpdates));
        var notification = await ReceiveAsync(ownerNotifications);
        Assert.Equal(ticket.Id, notification.TicketId);
        Assert.Equal("Test Agent picked up your ticket.", notification.Message);
    }
}
