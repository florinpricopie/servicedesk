using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Domain;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Tickets.Creation;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class TicketCreationTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Creating_ticket_debits_one_credit_and_rejects_invalid_or_unfunded_requests()
    {
        var owner = await fixture.CreateUserAsync("Client", credits: 1);
        using var client = await fixture.ClientForAsync(owner);

        using var invalid = await client.PostAsJsonAsync("/api/tickets", new
        {
            title = "", description = "Description", category = "Technical", priority = "High"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal((1, 0), await fixture.UserStateAsync(owner.Id));

        using var created = await client.PostAsJsonAsync("/api/tickets", TicketRequest);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ticket = await created.Content.ReadFromJsonAsync<TicketDto>();
        Assert.NotNull(ticket);
        Assert.Equal($"/api/tickets/{ticket.Id}", created.Headers.Location?.ToString());
        Assert.Equal("Test support request", ticket.Title);
        Assert.Equal("Please help with this test issue.", ticket.Description);
        Assert.Equal(TicketStatus.Open, ticket.StatusId);
        Assert.Equal(owner.Id, ticket.CreatedById);
        Assert.Null(ticket.AssignedToId);
        Assert.Equal((0, 1), await fixture.UserStateAsync(owner.Id));

        using var unfunded = await client.PostAsJsonAsync("/api/tickets", TicketRequest);
        Assert.Equal(HttpStatusCode.Conflict, unfunded.StatusCode);
        Assert.Equal("You have no support credits remaining.", (await unfunded.Content.ReadFromJsonAsync<ErrorResponse>())?.Message);
        Assert.Equal((0, 1), await fixture.UserStateAsync(owner.Id));
    }

    [Fact]
    public async Task Failed_ticket_insert_rolls_back_credit_debit()
    {
        var owner = await fixture.CreateUserAsync("Client", credits: 1);
        using var client = await fixture.ClientForAsync(owner);
        await fixture.RejectRollbackTestTicketsAsync(true);
        try
        {
            // TestServer propagates an unhandled database exception to the caller.
            await Assert.ThrowsAsync<DbUpdateException>(() => client.PostAsJsonAsync("/api/tickets", new
            {
                title = "Force rollback test", description = "Test insert failure", category = "Technical", priority = "High"
            }));
            Assert.Equal((1, 0), await fixture.UserStateAsync(owner.Id));
        }
        finally
        {
            await fixture.RejectRollbackTestTicketsAsync(false);
        }
    }
}
