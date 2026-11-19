using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Npgsql;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Tickets.Concurrency;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class TicketConcurrencyTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Concurrent_claims_have_one_winner_and_create_one_notification()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var firstAgent = await fixture.CreateUserAsync("Agent");
        var secondAgent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var firstClient = await fixture.ClientForAsync(firstAgent);
        using var secondClient = await fixture.ClientForAsync(secondAgent);
        var ticket = await CreateTicketAsync(ownerClient);

        // Hold this row until both application UPDATEs are actually waiting in
        // PostgreSQL, rather than merely starting two client tasks at once.
        await using var lockConnection = new NpgsqlConnection(fixture.ConnectionString);
        await lockConnection.OpenAsync();
        await using var transaction = await lockConnection.BeginTransactionAsync();
        await using (var rowLock = new NpgsqlCommand("SELECT \"Id\" FROM \"Tickets\" WHERE \"Id\" = @id FOR UPDATE", lockConnection, transaction))
        {
            rowLock.Parameters.AddWithValue("id", ticket.Id);
            Assert.NotNull(await rowLock.ExecuteScalarAsync());
        }
        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", lockConnection, transaction);
        var blockerPid = (int)(await pidCommand.ExecuteScalarAsync())!;
        var firstClaim = firstClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        var secondClaim = secondClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        try
        {
            await WaitForBlockedTransactionsAsync(fixture.ConnectionString, blockerPid, 2);
        }
        finally
        {
            await transaction.CommitAsync();
        }
        using var firstResult = await firstClaim;
        using var secondResult = await secondClaim;

        Assert.Contains(HttpStatusCode.OK, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Contains(HttpStatusCode.Conflict, new[] { firstResult.StatusCode, secondResult.StatusCode });
        var expectedAgentId = firstResult.StatusCode == HttpStatusCode.OK ? firstAgent.Id : secondAgent.Id;
        var winningResponse = firstResult.StatusCode == HttpStatusCode.OK ? firstResult : secondResult;
        var claimedTicket = await winningResponse.Content.ReadFromJsonAsync<TicketDto>();
        Assert.Equal(expectedAgentId, claimedTicket?.AssignedToId);
        Assert.Equal((expectedAgentId, "InProgress", 1), await fixture.AssignmentStateAsync(ticket.Id));
    }

    [Fact]
    public async Task Concurrent_ticket_creation_cannot_spend_the_same_credit_twice()
    {
        var owner = await fixture.CreateUserAsync("Client", credits: 1);
        using var firstClient = await fixture.ClientForAsync(owner);
        using var secondClient = await fixture.ClientForAsync(owner);
        await using var lockConnection = new NpgsqlConnection(fixture.ConnectionString);
        await lockConnection.OpenAsync();
        await using var transaction = await lockConnection.BeginTransactionAsync();
        await using (var rowLock = new NpgsqlCommand("SELECT \"Id\" FROM \"Users\" WHERE \"Id\" = @id FOR UPDATE", lockConnection, transaction))
        {
            rowLock.Parameters.AddWithValue("id", owner.Id);
            Assert.NotNull(await rowLock.ExecuteScalarAsync());
        }
        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", lockConnection, transaction);
        var blockerPid = (int)(await pidCommand.ExecuteScalarAsync())!;
        var first = firstClient.PostAsJsonAsync("/api/tickets", TicketRequest);
        var second = secondClient.PostAsJsonAsync("/api/tickets", TicketRequest);
        try
        {
            await WaitForBlockedTransactionsAsync(fixture.ConnectionString, blockerPid, 2);
        }
        finally
        {
            await transaction.CommitAsync();
        }
        using var firstResult = await first;
        using var secondResult = await second;
        Assert.Contains(HttpStatusCode.Created, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Contains(HttpStatusCode.Conflict, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Equal((0, 1), await fixture.UserStateAsync(owner.Id));
    }

    [Fact]
    public async Task Concurrent_resolutions_have_one_winner_and_create_one_resolution_notification()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var firstAgent = await fixture.ClientForAsync(agent);
        using var secondAgent = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await firstAgent.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        await using var lockConnection = new NpgsqlConnection(fixture.ConnectionString);
        await lockConnection.OpenAsync();
        await using var transaction = await lockConnection.BeginTransactionAsync();
        var blockerPid = await LockTicketAsync(lockConnection, transaction, ticket.Id);
        var first = firstAgent.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        var second = secondAgent.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        try
        {
            await WaitForBlockedTransactionsAsync(fixture.ConnectionString, blockerPid, 2);
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var firstResult = await first;
        using var secondResult = await second;
        Assert.Contains(HttpStatusCode.OK, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Contains(HttpStatusCode.Conflict, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Equal((agent.Id, "Resolved", 2), await fixture.AssignmentStateAsync(ticket.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Message_and_resolution_follow_ticket_lock_order(bool resolveFirst)
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        await using var lockConnection = new NpgsqlConnection(fixture.ConnectionString);
        await lockConnection.OpenAsync();
        await using var transaction = await lockConnection.BeginTransactionAsync();
        var blockerPid = await LockTicketAsync(lockConnection, transaction, ticket.Id);
        var statusPath = $"/api/tickets/{ticket.Id}/status";
        var messagePath = $"/api/tickets/{ticket.Id}/messages";
        Task<HttpResponseMessage> first = resolveFirst
            ? agentClient.PatchAsJsonAsync(statusPath, new { status = "Resolved" })
            : ownerClient.PostAsJsonAsync(messagePath, new { content = "Concurrent message" });
        Task<HttpResponseMessage>? second = null;
        try
        {
            // Ensure the first request has joined the database lock queue before starting the second.
            await WaitForBlockedTransactionsAsync(fixture.ConnectionString, blockerPid, 1);
            second = resolveFirst
                ? ownerClient.PostAsJsonAsync(messagePath, new { content = "Concurrent message" })
                : agentClient.PatchAsJsonAsync(statusPath, new { status = "Resolved" });
            await WaitForBlockedTransactionsAsync(fixture.ConnectionString, blockerPid, 2);
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var firstResult = await first;
        using var secondResult = await second!;
        Assert.Equal(HttpStatusCode.OK, firstResult.StatusCode);
        Assert.Equal(resolveFirst ? HttpStatusCode.Conflict : HttpStatusCode.OK, secondResult.StatusCode);
        using var history = await ownerClient.GetAsync(messagePath);
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        var messages = (await history.Content.ReadFromJsonAsync<MessageDto[]>())!;
        if (resolveFirst)
            Assert.Empty(messages);
        else
            Assert.Equal("Concurrent message", Assert.Single(messages).Content);
        Assert.Equal((agent.Id, "Resolved", resolveFirst ? 2 : 3), await fixture.AssignmentStateAsync(ticket.Id));
    }

    private static async Task<int> LockTicketAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, long ticketId)
    {
        await using var rowLock = new NpgsqlCommand("SELECT \"Id\" FROM \"Tickets\" WHERE \"Id\" = @id FOR UPDATE", connection, transaction);
        rowLock.Parameters.AddWithValue("id", ticketId);
        Assert.NotNull(await rowLock.ExecuteScalarAsync());
        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", connection, transaction);
        return (int)(await pidCommand.ExecuteScalarAsync())!;
    }

    private static async Task WaitForBlockedTransactionsAsync(string connectionString, int blockerPid, int expected)
    {
        await using var observer = new NpgsqlConnection(connectionString);
        await observer.OpenAsync();
        // The second transaction may wait on the first waiter rather than
        // directly on the held row lock; follow the full blocking chain.
        await using var countWaiting = new NpgsqlCommand("""
            WITH RECURSIVE blocked(pid) AS (
                SELECT pid FROM pg_stat_activity WHERE @blocker = ANY(pg_blocking_pids(pid))
                UNION
                SELECT activity.pid FROM pg_stat_activity AS activity
                JOIN blocked AS previous ON previous.pid = ANY(pg_blocking_pids(activity.pid))
            )
            SELECT COUNT(*) FROM blocked
            """, observer);
        countWaiting.Parameters.AddWithValue("blocker", blockerPid);
        var timer = Stopwatch.StartNew();
        long waiting = 0;
        while (timer.Elapsed < TimeSpan.FromSeconds(10))
        {
            waiting = (long)(await countWaiting.ExecuteScalarAsync())!;
            if (waiting >= expected) return;
            await Task.Delay(50);
        }
        Assert.Fail($"Expected {expected} concurrent transactions blocked by PostgreSQL backend {blockerPid}; observed {waiting}.");
    }
}
