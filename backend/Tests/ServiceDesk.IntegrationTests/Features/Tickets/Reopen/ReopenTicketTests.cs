using System.Net;
using System.Net.Http.Json;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Reopen;

public sealed class ReopenTicketTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Reopen_requires_the_assigned_agent_and_a_resolved_ticket()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        var otherAgent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var assignedClient = await Fixture.ClientForAsync(agent);
        using var otherClient = await Fixture.ClientForAsync(otherAgent);
        using var anonymous = Fixture.AnonymousClient();
        var ticket = await CreateTicketAsync(ownerClient);
        var path = $"/api/tickets/{ticket.Id}/reopen";

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerClient.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await assignedClient.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await assignedClient.PostAsync("/api/tickets/999999/reopen", null, TestCancellation)).StatusCode);
        using var claim = await assignedClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        using var wrongStatus = await assignedClient.PostAsync(path, null, TestCancellation);
        Assert.Equal(HttpStatusCode.Conflict, wrongStatus.StatusCode);
        Assert.Equal("Only resolved tickets can be reopened.",
            (await wrongStatus.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);
        Assert.Equal((agent.Id, "InProgress", 1), await Fixture.AssignmentStateAsync(ticket.Id));

        using var resolved = await assignedClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { statusId = 3 }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal((agent.Id, "Resolved", 2), await Fixture.AssignmentStateAsync(ticket.Id));
    }
}
