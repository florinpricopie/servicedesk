using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.Workflows;

public sealed class TicketValidationTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Ticket_errors_keep_role_validation_and_status_precedence()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var client = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var invalidTicket = new { title = "Bad category", description = "Description", category = "Invalid", priority = "High" };

        using var roleBeforeValidation = await agentClient.PostAsJsonAsync("/api/tickets", invalidTicket, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, roleBeforeValidation.StatusCode);
        using var validation = await client.PostAsJsonAsync("/api/tickets", invalidTicket, TestCancellation);
        Assert.Equal(HttpStatusCode.BadRequest, validation.StatusCode);
        using var validationBody = JsonDocument.Parse(await validation.Content.ReadAsStringAsync(TestCancellation));
        Assert.Equal("Provide a title (1–120 characters), description (1–5000), and a valid category and priority.",
            validationBody.RootElement.GetProperty("errors").GetProperty("ticket")[0].GetString());
        Assert.Equal((3, 0), await Fixture.UserStateAsync(owner.Id));

        const long missingId = long.MaxValue;
        using var forbiddenClaim = await client.PostAsync($"/api/tickets/{missingId}/assign", null, TestCancellation);
        using var missingClaim = await agentClient.PostAsync($"/api/tickets/{missingId}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenClaim.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, missingClaim.StatusCode);
        Assert.Equal("This ticket is no longer available.", (await missingClaim.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);

        using var forbiddenStatus = await client.PatchAsJsonAsync($"/api/tickets/{missingId}/status", new { status = "Open" }, TestCancellation);
        using var invalidStatus = await agentClient.PatchAsJsonAsync($"/api/tickets/{missingId}/status", new { status = "Open" }, TestCancellation);
        using var missingTicket = await agentClient.PatchAsJsonAsync($"/api/tickets/{missingId}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal("Only resolution is supported.", (await invalidStatus.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);
        Assert.Equal(HttpStatusCode.NotFound, missingTicket.StatusCode);

        var ticket = await CreateTicketAsync(client);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        using var resolved = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        using var repeated = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal("Only in-progress tickets can be resolved.", (await repeated.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))?.Message);
    }

    [Fact]
    public async Task Null_request_fields_keep_authorization_and_validation_precedence()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var invalidTicket = new { title = (string?)null, description = "Description", category = "Technical", priority = "High" };

        using var forbiddenCreate = await agentClient.PostAsJsonAsync("/api/tickets", invalidTicket, TestCancellation);
        using var invalidCreate = await ownerClient.PostAsJsonAsync("/api/tickets", invalidTicket, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);
        Assert.Equal((3, 0), await Fixture.UserStateAsync(owner.Id));

        using var forbiddenStatus = await ownerClient.PatchAsJsonAsync($"/api/tickets/{long.MaxValue}/status", new { status = (string?)null }, TestCancellation);
        using var invalidStatus = await agentClient.PatchAsJsonAsync($"/api/tickets/{long.MaxValue}/status", new { status = (string?)null }, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        var ticket = await CreateTicketAsync(ownerClient);
        var path = $"/api/tickets/{ticket.Id}/messages";
        using var beforeClaim = await ownerClient.PostAsJsonAsync(path, new { content = (string?)null }, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, beforeClaim.StatusCode);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var invalidMessage = await ownerClient.PostAsJsonAsync(path, new { content = (string?)null }, TestCancellation);
        Assert.Equal(HttpStatusCode.BadRequest, invalidMessage.StatusCode);
    }
}
