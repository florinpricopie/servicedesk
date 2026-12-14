using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.UnitTests.Support;

internal static class DomainTestData
{
    public static Ticket Ticket(long owner, long? assignee, string status = "InProgress") => new()
    {
        Title = "Example", Description = "Help", Category = "General", Priority = "Medium",
        CreatedById = owner, AssignedToId = assignee, StatusId = TicketStatuses.Parse(status) ?? throw new ArgumentException("Unknown fixture status", nameof(status))
    };
}
