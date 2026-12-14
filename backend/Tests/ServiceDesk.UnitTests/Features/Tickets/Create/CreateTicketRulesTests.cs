using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Tickets.Create;
using ServiceDesk.Domain;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Tickets.Create;

public sealed class CreateTicketRulesTests
{
    private static readonly CreateTicketCommand Valid = new("Title", "Help", "General", "High", new(1, UserRole.Client));

    [Fact]
    public void Role_is_checked_before_input()
    {
        var request = Valid with { User = new(1, UserRole.Agent), Title = "" };
        Assert.Equal(CreateTicketError.Forbidden, CreateTicketRules.Prepare(request).Error);
    }

    [Fact]
    public void Prepared_ticket_keeps_the_owner_and_catalog_values_and_starts_open()
    {
        var request = Valid with { Title = "  Printer  issue ", Description = "\tPlease help\n" };
        var result = CreateTicketRules.Prepare(request);

        Assert.Null(result.Error);
        var ticket = result.Value;
        Assert.Equal("Printer  issue", ticket.Title);
        Assert.Equal("Please help", ticket.Description);
        Assert.Equal(request.Category, ticket.Category);
        Assert.Equal(request.Priority, ticket.Priority);
        Assert.Equal(request.User.Id, ticket.CreatedById);
        Assert.Equal(TicketStatus.Open, ticket.StatusId);
        Assert.Null(ticket.AssignedToId);
    }

    [Fact]
    public void Limits_apply_after_trimming_and_catalog_values_are_exact()
    {
        var title = new string('a', 120);
        var description = new string('b', 5000);
        var ticket = CreateTicketRules.Prepare(Valid with { Title = " " + title, Description = description + " " }).Value;
        Assert.Equal(title, ticket.Title);
        Assert.Equal(description, ticket.Description);

        foreach (var request in new[]
        {
            Valid with { Title = null! }, Valid with { Description = null! },
            Valid with { Title = " " }, Valid with { Description = "" },
            Valid with { Title = new string('a', 121) }, Valid with { Description = new string('a', 5001) },
            Valid with { Category = "general" }, Valid with { Priority = "Urgent" }
        })
            Assert.Equal(CreateTicketError.InvalidTicket, CreateTicketRules.Prepare(request).Error);
    }
}
