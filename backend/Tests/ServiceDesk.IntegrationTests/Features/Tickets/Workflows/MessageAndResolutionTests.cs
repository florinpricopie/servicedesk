using Npgsql;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Features.Tickets.TicketConcurrencySupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Workflows;

public sealed class MessageAndResolutionTests(PostgresDatabase database) : PostgresTest(database)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Message_and_resolution_follow_ticket_lock_order(bool resolveFirst)
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        await using var lockConnection = new NpgsqlConnection(Fixture.ConnectionString);
        await lockConnection.OpenAsync(TestCancellation);
        await using var transaction = await lockConnection.BeginTransactionAsync(TestCancellation);
        var blockerPid = await LockTicketAsync(lockConnection, transaction, ticket.Id);
        var statusPath = $"/api/tickets/{ticket.Id}/status";
        var messagePath = $"/api/tickets/{ticket.Id}/messages";
        Task<HttpResponseMessage> first = resolveFirst
            ? agentClient.PatchAsJsonAsync(statusPath, new { status = "Resolved" }, TestCancellation)
            : ownerClient.PostAsJsonAsync(messagePath, new { content = "Concurrent message" }, TestCancellation);
        Task<HttpResponseMessage>? second = null;
        try
        {
            // Ensure the first request has joined the database lock queue before starting the second.
            await WaitForBlockedTransactionsAsync(Fixture.ConnectionString, blockerPid, 1);
            second = resolveFirst
                ? ownerClient.PostAsJsonAsync(messagePath, new { content = "Concurrent message" }, TestCancellation)
                : agentClient.PatchAsJsonAsync(statusPath, new { status = "Resolved" }, TestCancellation);
            await WaitForBlockedTransactionsAsync(Fixture.ConnectionString, blockerPid, 2);
        }
        finally
        {
            await transaction.CommitAsync(TestCancellation);
        }

        using var firstResult = await first;
        using var secondResult = await second!;
        Assert.Equal(HttpStatusCode.OK, firstResult.StatusCode);
        Assert.Equal(resolveFirst ? HttpStatusCode.Conflict : HttpStatusCode.OK, secondResult.StatusCode);
        using var history = await ownerClient.GetAsync(messagePath, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        var messages = (await history.Content.ReadFromJsonAsync<MessageDto[]>(TestCancellation))!;
        if (resolveFirst)
            Assert.Empty(messages);
        else
            Assert.Equal("Concurrent message", Assert.Single(messages).Content);
        Assert.Equal((agent.Id, "Resolved", resolveFirst ? 2 : 3), await Fixture.AssignmentStateAsync(ticket.Id));
    }
}
