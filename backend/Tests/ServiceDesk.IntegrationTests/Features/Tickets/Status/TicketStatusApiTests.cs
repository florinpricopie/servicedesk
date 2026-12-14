using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure.StaticData;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Status;

public sealed class TicketStatusApiTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Catalog_numeric_transitions_and_legacy_alias_are_consistent()
    {
        using var anonymous = Fixture.AnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/tickets/statuses", TestCancellation)).StatusCode);
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var client = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var catalog = await client.GetFromJsonAsync<TicketStatusDescriptor[]>("/api/tickets/statuses", TestCancellation);
        Assert.Equal(DescriptorData.TicketStatuses.Select(item => (item.Id, item.Code, item.Name)), catalog!.Select(item => (item.Id, item.Code, item.Name)));
        var created = await CreateTicketAsync(client);
        Assert.Equal(TicketStatus.Open, created.StatusId);
        Assert.Equal("Open", created.Status);
        var path = $"/api/tickets/{created.Id}/status";
        foreach (var payload in new object[]
        {
            new { statusId = 0 }, new { statusId = 999 }, new { statusId = 3, status = "Open" },
            new { statusId = 4 }, new { status = "Cancelled" }
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await agentClient.PatchAsJsonAsync(path, payload, TestCancellation)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync(path, payload, TestCancellation)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await agentClient.PostAsync($"/api/tickets/{created.Id}/assign", null, TestCancellation)).StatusCode);
        var resolved = await agentClient.PatchAsJsonAsync(path, new { statusId = (int)TicketStatus.Resolved }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        var json = await resolved.Content.ReadFromJsonAsync<JsonElement>(TestCancellation);
        Assert.Equal((int)TicketStatus.Resolved, json.GetProperty("statusId").GetInt32());
        Assert.Equal("Resolved", json.GetProperty("status").GetString());
    }
}
