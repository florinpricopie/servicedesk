using ServiceDesk.Application.Features.Tickets.Cancel;
using ServiceDesk.Domain;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Tickets.Cancel;

public sealed class CancelTicketRulesTests
{
    [Theory]
    [InlineData(TicketStatus.Open, CancelTicketError.NotCancellable)]
    [InlineData(TicketStatus.InProgress, null)]
    [InlineData(TicketStatus.Resolved, CancelTicketError.NotCancellable)]
    [InlineData(TicketStatus.Cancelled, CancelTicketError.NotCancellable)]
    public void Only_the_creator_can_cancel_an_assigned_request_in_progress(TicketStatus status, CancelTicketError? expected)
    {
        var ticket = InProgressTicket(2);
        ticket.StatusId = status;
        Assert.Equal(expected, CancelTicketRules.Validate(ticket, 1));
        Assert.Equal(CancelTicketError.NotFound, CancelTicketRules.Validate(ticket, 3));
    }

    [Fact]
    public void An_unassigned_ticket_cannot_be_cancelled()
    {
        var ticket = InProgressTicket(null);
        Assert.Equal(CancelTicketError.NotCancellable, CancelTicketRules.Validate(ticket, 1));
    }

    private static Ticket InProgressTicket(long? agentId) => new()
    {
        Title = "Example", Description = "Help", Category = "General", Priority = "Medium",
        StatusId = TicketStatus.InProgress, CreatedById = 1, AssignedToId = agentId
    };
}
