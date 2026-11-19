using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Tickets.Access;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class TicketAccessTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Ticket_errors_keep_role_validation_and_status_precedence()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var client = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var invalidTicket = new { title = "Bad category", description = "Description", category = "Invalid", priority = "High" };

        using var roleBeforeValidation = await agentClient.PostAsJsonAsync("/api/tickets", invalidTicket);
        Assert.Equal(HttpStatusCode.Forbidden, roleBeforeValidation.StatusCode);
        using var validation = await client.PostAsJsonAsync("/api/tickets", invalidTicket);
        Assert.Equal(HttpStatusCode.BadRequest, validation.StatusCode);
        using var validationBody = JsonDocument.Parse(await validation.Content.ReadAsStringAsync());
        Assert.Equal("Provide a title (1–120 characters), description (1–5000), and a valid category and priority.",
            validationBody.RootElement.GetProperty("errors").GetProperty("ticket")[0].GetString());
        Assert.Equal((3, 0), await fixture.UserStateAsync(owner.Id));

        const long missingId = long.MaxValue;
        using var forbiddenClaim = await client.PostAsync($"/api/tickets/{missingId}/assign", null);
        using var missingClaim = await agentClient.PostAsync($"/api/tickets/{missingId}/assign", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenClaim.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, missingClaim.StatusCode);
        Assert.Equal("This ticket is no longer available.", (await missingClaim.Content.ReadFromJsonAsync<ErrorResponse>())?.Message);

        using var forbiddenStatus = await client.PatchAsJsonAsync($"/api/tickets/{missingId}/status", new { status = "Open" });
        using var invalidStatus = await agentClient.PatchAsJsonAsync($"/api/tickets/{missingId}/status", new { status = "Open" });
        using var missingTicket = await agentClient.PatchAsJsonAsync($"/api/tickets/{missingId}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal("Only resolution is supported.", (await invalidStatus.Content.ReadFromJsonAsync<ErrorResponse>())?.Message);
        Assert.Equal(HttpStatusCode.NotFound, missingTicket.StatusCode);

        var ticket = await CreateTicketAsync(client);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        using var resolved = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        using var repeated = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal("Only in-progress tickets can be resolved.", (await repeated.Content.ReadFromJsonAsync<ErrorResponse>())?.Message);
    }

    [Fact]
    public async Task Null_request_fields_keep_authorization_and_validation_precedence()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var agentClient = await fixture.ClientForAsync(agent);
        var invalidTicket = new { title = (string?)null, description = "Description", category = "Technical", priority = "High" };

        using var forbiddenCreate = await agentClient.PostAsJsonAsync("/api/tickets", invalidTicket);
        using var invalidCreate = await ownerClient.PostAsJsonAsync("/api/tickets", invalidTicket);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);
        Assert.Equal((3, 0), await fixture.UserStateAsync(owner.Id));

        using var forbiddenStatus = await ownerClient.PatchAsJsonAsync($"/api/tickets/{long.MaxValue}/status", new { status = (string?)null });
        using var invalidStatus = await agentClient.PatchAsJsonAsync($"/api/tickets/{long.MaxValue}/status", new { status = (string?)null });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        var ticket = await CreateTicketAsync(ownerClient);
        var path = $"/api/tickets/{ticket.Id}/messages";
        using var beforeClaim = await ownerClient.PostAsJsonAsync(path, new { content = (string?)null });
        Assert.Equal(HttpStatusCode.Forbidden, beforeClaim.StatusCode);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var invalidMessage = await ownerClient.PostAsJsonAsync(path, new { content = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, invalidMessage.StatusCode);
    }

    [Fact]
    public async Task Authentication_roles_and_ticket_visibility_are_enforced_on_server()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var otherClient = await fixture.CreateUserAsync("Client");
        var assignedAgent = await fixture.CreateUserAsync("Agent");
        var otherAgent = await fixture.CreateUserAsync("Agent");
        using var anonymous = fixture.AnonymousClient();
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var outsiderClient = await fixture.ClientForAsync(otherClient);
        using var agentClient = await fixture.ClientForAsync(assignedAgent);
        using var otherAgentClient = await fixture.ClientForAsync(otherAgent);
        var ticket = await CreateTicketAsync(ownerClient);

        using var unauthenticated = await anonymous.GetAsync("/api/tickets");
        using var agentCannotCreate = await agentClient.PostAsJsonAsync("/api/tickets", TicketRequest);
        using var clientCannotClaim = await ownerClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        using var outsiderCannotView = await outsiderClient.GetAsync($"/api/tickets/{ticket.Id}");
        using var agentSeesQueue = await otherAgentClient.GetAsync($"/api/tickets/{ticket.Id}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, agentCannotCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, clientCannotClaim.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderCannotView.StatusCode);
        Assert.Equal(HttpStatusCode.OK, agentSeesQueue.StatusCode);

        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var ownerCanView = await ownerClient.GetAsync($"/api/tickets/{ticket.Id}");
        using var assignedCanView = await agentClient.GetAsync($"/api/tickets/{ticket.Id}");
        using var unassignedCannotView = await otherAgentClient.GetAsync($"/api/tickets/{ticket.Id}");
        using var unassignedCannotResolve = await otherAgentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        using var clientCannotResolve = await ownerClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, ownerCanView.StatusCode);
        Assert.Equal(HttpStatusCode.OK, assignedCanView.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unassignedCannotView.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unassignedCannotResolve.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, clientCannotResolve.StatusCode);
    }

    [Fact]
    public async Task Ticket_list_returns_only_visible_tickets_in_newest_first_order()
    {
        var firstOwner = await fixture.CreateUserAsync("Client");
        var secondOwner = await fixture.CreateUserAsync("Client");
        var firstAgent = await fixture.CreateUserAsync("Agent");
        var secondAgent = await fixture.CreateUserAsync("Agent");
        using var firstOwnerClient = await fixture.ClientForAsync(firstOwner);
        using var secondOwnerClient = await fixture.ClientForAsync(secondOwner);
        using var firstAgentClient = await fixture.ClientForAsync(firstAgent);
        using var secondAgentClient = await fixture.ClientForAsync(secondAgent);

        var firstOpen = await CreateTicketAsync(firstOwnerClient);
        var secondOpen = await CreateTicketAsync(secondOwnerClient);
        var assignedFirst = await CreateTicketAsync(firstOwnerClient);
        var assignedSecond = await CreateTicketAsync(secondOwnerClient);
        var resolvedFirst = await CreateTicketAsync(firstOwnerClient);
        using var firstClaim = await firstAgentClient.PostAsync($"/api/tickets/{assignedFirst.Id}/assign", null);
        using var secondClaim = await secondAgentClient.PostAsync($"/api/tickets/{assignedSecond.Id}/assign", null);
        using var resolvedClaim = await firstAgentClient.PostAsync($"/api/tickets/{resolvedFirst.Id}/assign", null);
        using var resolve = await firstAgentClient.PatchAsJsonAsync($"/api/tickets/{resolvedFirst.Id}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, firstClaim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondClaim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolvedClaim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);

        // Use distinct timestamps so ordering does not depend on clock resolution.
        var ids = new[] { firstOpen.Id, secondOpen.Id, assignedFirst.Id, assignedSecond.Id, resolvedFirst.Id };
        await fixture.SetTicketDatesAsync(ids);
        var firstOwnerList = await ListTicketsAsync(firstOwnerClient);
        var secondOwnerList = await ListTicketsAsync(secondOwnerClient);
        var firstAgentList = await ListTicketsAsync(firstAgentClient);
        var secondAgentList = await ListTicketsAsync(secondAgentClient);

        Assert.All(firstOwnerList, item => Assert.Equal(firstOwner.Id, item.CreatedById));
        Assert.All(secondOwnerList, item => Assert.Equal(secondOwner.Id, item.CreatedById));
        Assert.All(firstAgentList, item => Assert.True(item.Status == "Open" || item.AssignedToId == firstAgent.Id));
        Assert.All(secondAgentList, item => Assert.True(item.Status == "Open" || item.AssignedToId == secondAgent.Id));
        Assert.Equal(new[] { resolvedFirst.Id, assignedFirst.Id, firstOpen.Id }, RelevantIds(firstOwnerList, ids));
        Assert.Equal(new[] { assignedSecond.Id, secondOpen.Id }, RelevantIds(secondOwnerList, ids));
        Assert.Equal(new[] { resolvedFirst.Id, assignedFirst.Id, secondOpen.Id, firstOpen.Id }, RelevantIds(firstAgentList, ids));
        Assert.Equal(new[] { assignedSecond.Id, secondOpen.Id, firstOpen.Id }, RelevantIds(secondAgentList, ids));
        foreach (var list in new[] { firstOwnerList, secondOwnerList, firstAgentList, secondAgentList })
            Assert.True(list.Zip(list.Skip(1), (previous, next) => previous.CreatedAt >= next.CreatedAt).All(ordered => ordered));

        var assignedTicket = firstAgentList.Single(item => item.Id == assignedFirst.Id);
        Assert.Equal("Test Client", assignedTicket.CreatedByName);
        Assert.Equal("Test Agent", assignedTicket.AssignedToName);
        Assert.Equal("InProgress", assignedTicket.Status);
    }

    private static async Task<TicketDto[]> ListTicketsAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/tickets");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TicketDto[]>())!;
    }

    private static long[] RelevantIds(IEnumerable<TicketDto> tickets, long[] ids) =>
        tickets.Where(ticket => ids.Contains(ticket.Id)).Select(ticket => ticket.Id).ToArray();
}
