using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.IntegrationTests.Features.Tickets;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Persistence;

[Trait("Category", "PostgresIntegration")]
public sealed class SchemaIsolationTests(PostgresDatabase database)
{
    [Fact]
    public async Task Concurrent_hosts_isolate_users_and_constraints_and_drop_the_schema_on_disposal()
    {
        var token = TestContext.Current.CancellationToken;
        await using var first = new PostgresApiFixture(database);
        string secondSchema;
        await using (var second = new PostgresApiFixture(database))
        {
            await Task.WhenAll(first.InitializeAsync().AsTask(), second.InitializeAsync().AsTask());
            secondSchema = new NpgsqlConnectionStringBuilder(second.ConnectionString).SearchPath!;
            await first.CreateUserAsync("Client");
            await using var db = second.OpenDatabase();
            Assert.False(await db.Users.AnyAsync(token));

            // A restriction left active in the first schema must not break a claim in the second.
            await first.RejectTicketLifecycleNotificationsAsync(true);
            using var client = await second.ClientForAsync(await second.CreateUserAsync("Client"));
            using var agent = await second.ClientForAsync(await second.CreateUserAsync("Agent"));
            var ticket = await CreateTicketAsync(client);
            using var response = await agent.PostAsync($"/api/tickets/{ticket.Id}/assign", null, token);
            response.EnsureSuccessStatusCode();
        }

        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand("SELECT 1 FROM pg_namespace WHERE nspname = @name", connection);
        command.Parameters.AddWithValue("name", secondSchema);
        Assert.Null(await command.ExecuteScalarAsync(token));
    }
}
