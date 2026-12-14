using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Get;

public sealed class GetTicketTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Authentication_roles_and_ticket_visibility_are_enforced_on_server()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var otherClient = await Fixture.CreateUserAsync("Client");
        var assignedAgent = await Fixture.CreateUserAsync("Agent");
        var otherAgent = await Fixture.CreateUserAsync("Agent");
        using var anonymous = Fixture.AnonymousClient();
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var outsiderClient = await Fixture.ClientForAsync(otherClient);
        using var agentClient = await Fixture.ClientForAsync(assignedAgent);
        using var otherAgentClient = await Fixture.ClientForAsync(otherAgent);
        var ticket = await CreateTicketAsync(ownerClient);

        using var unauthenticated = await anonymous.GetAsync("/api/tickets", TestCancellation);
        using var agentCannotCreate = await agentClient.PostAsJsonAsync("/api/tickets", TicketRequest, TestCancellation);
        using var clientCannotClaim = await ownerClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        using var outsiderCannotView = await outsiderClient.GetAsync($"/api/tickets/{ticket.Id}", TestCancellation);
        using var agentSeesQueue = await otherAgentClient.GetAsync($"/api/tickets/{ticket.Id}", TestCancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, agentCannotCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, clientCannotClaim.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderCannotView.StatusCode);
        Assert.Equal(HttpStatusCode.OK, agentSeesQueue.StatusCode);

        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var ownerCanView = await ownerClient.GetAsync($"/api/tickets/{ticket.Id}", TestCancellation);
        using var assignedCanView = await agentClient.GetAsync($"/api/tickets/{ticket.Id}", TestCancellation);
        using var unassignedCannotView = await otherAgentClient.GetAsync($"/api/tickets/{ticket.Id}", TestCancellation);
        using var unassignedCannotResolve = await otherAgentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        using var clientCannotResolve = await ownerClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, ownerCanView.StatusCode);
        Assert.Equal(HttpStatusCode.OK, assignedCanView.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unassignedCannotView.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unassignedCannotResolve.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, clientCannotResolve.StatusCode);
    }
}
