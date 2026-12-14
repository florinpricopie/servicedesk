using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Features.Tickets.TicketConcurrencySupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Workflows;

public sealed class TicketActionTransactionsTests(PostgresDatabase database) : PostgresTest(database)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancellation_and_resolution_follow_ticket_lock_order(bool cancelFirst)
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var id = await CreateAndClaimAsync(ownerClient, agentClient);

        Task<HttpResponseMessage> Cancel() => ownerClient.PostAsync($"/api/tickets/{id}/cancel", null, TestCancellation);
        Task<HttpResponseMessage> Resolve() => agentClient.PatchAsJsonAsync($"/api/tickets/{id}/status", new { statusId = 3 }, TestCancellation);

        await AssertCompetingWritesAsync(id, cancelFirst ? Cancel : Resolve, cancelFirst ? Resolve : Cancel);
        Assert.Equal((agent.Id, cancelFirst ? "Cancelled" : "Resolved", 2), await Fixture.AssignmentStateAsync(id));
    }

    [Theory]
    [InlineData("reopen", "InProgress", 3)]
    [InlineData("cancel", "Cancelled", 2)]
    public async Task Duplicate_action_requests_commit_one_notification(string action, string nextStatus, int notificationCount)
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var id = await CreateAndClaimAsync(ownerClient, agentClient);
        if (action == "reopen") await ResolveAsync(agentClient, id);
        var actor = action == "reopen" ? agentClient : ownerClient;
        Task<HttpResponseMessage> Send() => actor.PostAsync($"/api/tickets/{id}/{action}", null, TestCancellation);

        await AssertCompetingWritesAsync(id, Send, Send);
        Assert.Equal((agent.Id, nextStatus, notificationCount), await Fixture.AssignmentStateAsync(id));
    }

    [Theory]
    [InlineData("reopen", "Resolved", "InProgress", 2)]
    [InlineData("cancel", "InProgress", "Cancelled", 1)]
    public async Task A_failed_notification_rolls_back_status_before_publishing(
        string action, string previousStatus, string nextStatus, int previousNotificationCount)
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var id = await CreateAndClaimAsync(ownerClient, agentClient);
        if (action == "reopen") await ResolveAsync(agentClient, id);
        var actor = action == "reopen" ? agentClient : ownerClient;
        var path = $"/api/tickets/{id}/{action}";

        await using var ownerHub = Fixture.HubFor(ownerClient);
        await using var agentHub = Fixture.HubFor(agentClient);
        var events = Channel.CreateUnbounded<string>();
        using var ownerUpdate = ownerHub.On<TicketDto>("TicketUpdated", _ => events.Writer.TryWrite("owner update"));
        using var agentUpdate = agentHub.On<TicketDto>("TicketUpdated", _ => events.Writer.TryWrite("agent update"));
        using var ownerNotice = ownerHub.On<NotificationDto>("NotificationCreated", _ => events.Writer.TryWrite("owner notice"));
        using var agentNotice = agentHub.On<NotificationDto>("NotificationCreated", _ => events.Writer.TryWrite("agent notice"));
        await Task.WhenAll(ownerHub.StartAsync(TestCancellation), agentHub.StartAsync(TestCancellation));

        await Fixture.RejectTicketLifecycleNotificationsAsync(true);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => actor.PostAsync(path, null, TestCancellation));
            Assert.Equal((agent.Id, previousStatus, previousNotificationCount), await Fixture.AssignmentStateAsync(id));
            await Task.WhenAll(ownerHub.InvokeAsync("LeaveTicket", 0L, TestCancellation), agentHub.InvokeAsync("LeaveTicket", 0L, TestCancellation));
            Assert.False(events.Reader.TryRead(out _));
        }
        finally
        {
            await Fixture.RejectTicketLifecycleNotificationsAsync(false);
        }

        using var retry = await actor.PostAsync(path, null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal((agent.Id, nextStatus, previousNotificationCount + 1), await Fixture.AssignmentStateAsync(id));
    }

    private static async Task<long> CreateAndClaimAsync(HttpClient owner, HttpClient agent)
    {
        var ticket = await CreateTicketAsync(owner);
        using var claim = await agent.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        return ticket.Id;
    }

    private static async Task ResolveAsync(HttpClient agent, long id)
    {
        using var response = await agent.PatchAsJsonAsync($"/api/tickets/{id}/status", new { statusId = 3 }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task AssertCompetingWritesAsync(long id, Func<Task<HttpResponseMessage>> firstWrite, Func<Task<HttpResponseMessage>> secondWrite)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync(TestCancellation);
        await using var transaction = await connection.BeginTransactionAsync(TestCancellation);
        var blocker = await LockTicketAsync(connection, transaction, id);
        var first = firstWrite();
        Task<HttpResponseMessage>? second = null;
        try
        {
            await WaitForBlockedTransactionsAsync(Fixture.ConnectionString, blocker, 1);
            second = secondWrite();
            await WaitForBlockedTransactionsAsync(Fixture.ConnectionString, blocker, 2);
        }
        finally
        {
            await transaction.CommitAsync(TestCancellation);
        }

        using var firstResponse = await first;
        using var secondResponse = await second!;
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }
}
