using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Tickets.List;

public sealed class ListTicketsTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Ticket_list_returns_only_visible_tickets_in_newest_first_order()
    {
        var firstOwner = await Fixture.CreateUserAsync("Client");
        var secondOwner = await Fixture.CreateUserAsync("Client");
        var firstAgent = await Fixture.CreateUserAsync("Agent");
        var secondAgent = await Fixture.CreateUserAsync("Agent");
        using var firstOwnerClient = await Fixture.ClientForAsync(firstOwner);
        using var secondOwnerClient = await Fixture.ClientForAsync(secondOwner);
        using var firstAgentClient = await Fixture.ClientForAsync(firstAgent);
        using var secondAgentClient = await Fixture.ClientForAsync(secondAgent);

        var firstOpen = await CreateTicketAsync(firstOwnerClient);
        var secondOpen = await CreateTicketAsync(secondOwnerClient);
        var assignedFirst = await CreateTicketAsync(firstOwnerClient);
        var assignedSecond = await CreateTicketAsync(secondOwnerClient);
        var resolvedFirst = await CreateTicketAsync(firstOwnerClient);
        using var firstClaim = await firstAgentClient.PostAsync($"/api/tickets/{assignedFirst.Id}/assign", null, TestCancellation);
        using var secondClaim = await secondAgentClient.PostAsync($"/api/tickets/{assignedSecond.Id}/assign", null, TestCancellation);
        using var resolvedClaim = await firstAgentClient.PostAsync($"/api/tickets/{resolvedFirst.Id}/assign", null, TestCancellation);
        using var resolve = await firstAgentClient.PatchAsJsonAsync($"/api/tickets/{resolvedFirst.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, firstClaim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondClaim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolvedClaim.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);

        // Use distinct timestamps so ordering does not depend on clock resolution.
        var ids = new[] { firstOpen.Id, secondOpen.Id, assignedFirst.Id, assignedSecond.Id, resolvedFirst.Id };
        await Fixture.SetTicketDatesAsync(ids);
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
