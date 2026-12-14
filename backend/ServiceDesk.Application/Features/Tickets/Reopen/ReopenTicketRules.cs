using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Reopen;

internal static class ReopenTicketRules
{
    public static ReopenTicketError? Validate(Ticket ticket, long agentId)
    {
        if (ticket.AssignedToId != agentId) return ReopenTicketError.NotFound;
        return ticket.StatusId == TicketStatus.Resolved ? null : ReopenTicketError.NotResolved;
    }
}
