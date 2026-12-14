using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Tickets.Resolve;
using ServiceDesk.Domain;
using ServiceDesk.UnitTests.Support;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Tickets.Resolve;

public sealed class ResolveTicketRulesTests
{
    [Fact]
    public void Only_agents_can_request_resolution()
    {
        var request = new ResolveTicketCommand(7, null, new(2, UserRole.Client));
        Assert.Equal(ResolveTicketError.Forbidden, ResolveTicketRules.Validate(request));
        var agent = request with { User = new(2, UserRole.Agent) };
        Assert.Equal(ResolveTicketError.InvalidStatus, ResolveTicketRules.Validate(agent));
        Assert.Equal(ResolveTicketError.InvalidStatus, ResolveTicketRules.Validate(agent with { Status = TicketStatus.Open }));
        Assert.Null(ResolveTicketRules.Validate(agent with { Status = TicketStatus.Resolved }));
    }

    [Theory]
    [InlineData(null, "Open", ResolveTicketError.NotFound)]
    [InlineData(3L, "Resolved", ResolveTicketError.NotFound)]
    [InlineData(2L, "Resolved", ResolveTicketError.NotInProgress)]
    [InlineData(2L, "InProgress", null)]
    public void Assignment_is_checked_before_status(long? assignee, string status, ResolveTicketError? expected)
    {
        var ticket = DomainTestData.Ticket(1, assignee, status);
        Assert.Equal(expected, ResolveTicketRules.CheckAssignmentAndStatus(ticket, 2));
    }
}
