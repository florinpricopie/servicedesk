using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Contracts.JsonContract;

namespace ServiceDesk.IntegrationTests.Contracts;

public sealed class AccountContractTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Session_and_balance_share_the_same_credit_count_and_never_serialize_private_fields()
    {
        var owner = await Fixture.CreateUserAsync("Client", credits: 7);
        using var client = await Fixture.ClientForAsync(owner);
        var session = await client.GetFromJsonAsync<JsonElement>("/api/auth/me", TestCancellation);
        Fields(session, "id", "name", "email", "role", "credits");
        Assert.Equal(7, session.GetProperty("credits").GetInt32());
        var balance = await client.GetFromJsonAsync<JsonElement>("/api/billing/status", TestCancellation);
        Fields(balance, "enabled", "credits");
        Assert.False(balance.GetProperty("enabled").GetBoolean());
        Assert.Equal(7, balance.GetProperty("credits").GetInt32());
    }

    [Fact]
    public async Task Invalid_ticket_returns_a_validation_problem_with_a_ticket_error()
    {
        using var client = await Fixture.ClientForAsync(await Fixture.CreateUserAsync("Client"));
        using var response = await client.PostAsJsonAsync("/api/tickets",
            new { title = "", description = "Help", priority = "High", category = "General" }, TestCancellation);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellation);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.String, problem.GetProperty("errors").GetProperty("ticket")[0].ValueKind);
    }
}
