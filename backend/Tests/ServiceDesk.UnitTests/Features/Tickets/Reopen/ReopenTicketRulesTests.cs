using ServiceDesk.Application.Features.Tickets.Reopen;
using ServiceDesk.Domain;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Tickets.Reopen;

public sealed class ReopenTicketRulesTests
{
    [Theory]
    [InlineData(TicketStatus.Open, ReopenTicketError.NotResolved)]
    [InlineData(TicketStatus.InProgress, ReopenTicketError.NotResolved)]
    [InlineData(TicketStatus.Resolved, null)]
    [InlineData(TicketStatus.Cancelled, ReopenTicketError.NotResolved)]
    public void Only_the_assigned_agent_can_reopen_a_resolved_ticket(TicketStatus status, ReopenTicketError? expected)
    {
        var ticket = ResolvedTicket(2);
        ticket.StatusId = status;
        Assert.Equal(expected, ReopenTicketRules.Validate(ticket, 2));
        Assert.Equal(ReopenTicketError.NotFound, ReopenTicketRules.Validate(ticket, 3));
    }

    [Fact]
    public void A_ticket_without_an_assignment_is_hidden_from_the_agent()
    {
        var ticket = ResolvedTicket(null);
        Assert.Equal(ReopenTicketError.NotFound, ReopenTicketRules.Validate(ticket, 2));
    }

    private static Ticket ResolvedTicket(long? agentId) => new()
    {
        Title = "Example", Description = "Help", Category = "General", Priority = "Medium",
        StatusId = TicketStatus.Resolved, AssignedToId = agentId
    };
}
