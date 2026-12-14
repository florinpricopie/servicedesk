using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Domain;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Features.Tickets.TicketConcurrencySupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Create;

public sealed class CreateTicketTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Creating_ticket_debits_one_credit_and_rejects_invalid_or_unfunded_requests()
    {
        var owner = await Fixture.CreateUserAsync("Client", credits: 1);
        using var client = await Fixture.ClientForAsync(owner);

        using var invalid = await client.PostAsJsonAsync("/api/tickets", new
        {
            title = "", description = "Description", category = "Technical", priority = "High"
        }, TestCancellation);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal((1, 0), await Fixture.UserStateAsync(owner.Id));

        using var created = await client.PostAsJsonAsync("/api/tickets", TicketRequest, TestCancellation);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ticket = await created.Content.ReadFromJsonAsync<TicketDto>(TestCancellation);
        Assert.NotNull(ticket);
        Assert.Equal($"/api/tickets/{ticket.Id}", created.Headers.Location?.ToString());
        Assert.Equal("Test support request", ticket.Title);
        Assert.Equal("Please help with this test issue.", ticket.Description);
        Assert.Equal(TicketStatus.Open, ticket.StatusId);
        Assert.Equal(owner.Id, ticket.CreatedById);
        Assert.Null(ticket.AssignedToId);
        Assert.Equal((0, 1), await Fixture.UserStateAsync(owner.Id));

        using var unfunded = await client.PostAsJsonAsync("/api/tickets", TicketRequest, TestCancellation);
        Assert.Equal(HttpStatusCode.Conflict, unfunded.StatusCode);
        Assert.Equal("You have no support credits remaining.", (await unfunded.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);
        Assert.Equal((0, 1), await Fixture.UserStateAsync(owner.Id));
    }

    [Fact]
    public async Task Failed_ticket_insert_rolls_back_credit_debit()
    {
        var owner = await Fixture.CreateUserAsync("Client", credits: 1);
        using var client = await Fixture.ClientForAsync(owner);
        await Fixture.RejectRollbackTestTicketsAsync(true);
        try
        {
            // TestServer propagates an unhandled database exception to the caller.
            await Assert.ThrowsAsync<DbUpdateException>(() => client.PostAsJsonAsync("/api/tickets", new
            {
                title = "Force rollback test", description = "Test insert failure", category = "Technical", priority = "High"
            }, TestCancellation));
            Assert.Equal((1, 0), await Fixture.UserStateAsync(owner.Id));
        }
        finally
        {
            await Fixture.RejectRollbackTestTicketsAsync(false);
        }
    }

    [Fact]
    public async Task Concurrent_ticket_creation_cannot_spend_the_same_credit_twice()
    {
        var owner = await Fixture.CreateUserAsync("Client", credits: 1);
        using var firstClient = await Fixture.ClientForAsync(owner);
        using var secondClient = await Fixture.ClientForAsync(owner);
        await using var lockConnection = new NpgsqlConnection(Fixture.ConnectionString);
        await lockConnection.OpenAsync(TestCancellation);
        await using var transaction = await lockConnection.BeginTransactionAsync(TestCancellation);
        await using (var rowLock = new NpgsqlCommand("SELECT \"Id\" FROM \"Users\" WHERE \"Id\" = @id FOR UPDATE", lockConnection, transaction))
        {
            rowLock.Parameters.AddWithValue("id", owner.Id);
            Assert.NotNull(await rowLock.ExecuteScalarAsync(TestCancellation));
        }
        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", lockConnection, transaction);
        var blockerPid = (int)(await pidCommand.ExecuteScalarAsync(TestCancellation))!;
        var first = firstClient.PostAsJsonAsync("/api/tickets", TicketRequest, TestCancellation);
        var second = secondClient.PostAsJsonAsync("/api/tickets", TicketRequest, TestCancellation);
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
        Assert.Contains(HttpStatusCode.Created, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Contains(HttpStatusCode.Conflict, new[] { firstResult.StatusCode, secondResult.StatusCode });
        Assert.Equal((0, 1), await Fixture.UserStateAsync(owner.Id));
    }
}
