using System.Net;
using System.Net.Http.Json;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Cancel;

public sealed class CancelTicketTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Cancel_requires_the_creator_and_an_assigned_in_progress_ticket()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var other = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var otherClient = await Fixture.ClientForAsync(other);
        using var agentClient = await Fixture.ClientForAsync(agent);
        using var anonymous = Fixture.AnonymousClient();
        var ticket = await CreateTicketAsync(ownerClient);
        var path = $"/api/tickets/{ticket.Id}/cancel";

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agentClient.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await ownerClient.PostAsync("/api/tickets/999999/cancel", null, TestCancellation)).StatusCode);
        using var open = await ownerClient.PostAsync(path, null, TestCancellation);
        Assert.Equal(HttpStatusCode.Conflict, open.StatusCode);
        Assert.Equal("Only assigned in-progress tickets can be cancelled.",
            (await open.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);
        Assert.Equal(((long?)null, "Open", 0), await Fixture.AssignmentStateAsync(ticket.Id));

        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.PostAsync(path, null, TestCancellation)).StatusCode);
        using var resolved = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { statusId = 3 }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ownerClient.PostAsync(path, null, TestCancellation)).StatusCode);
        Assert.Equal((agent.Id, "Resolved", 2), await Fixture.AssignmentStateAsync(ticket.Id));
    }
}
