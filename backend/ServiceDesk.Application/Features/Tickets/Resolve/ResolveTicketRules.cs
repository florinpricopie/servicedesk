using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Resolve;

internal static class ResolveTicketRules
{
    public static ResolveTicketError? Validate(ResolveTicketCommand request)
    {
        if (request.User.Role != UserRole.Agent) return ResolveTicketError.Forbidden;
        return request.Status == TicketStatus.Resolved ? null : ResolveTicketError.InvalidStatus;
    }

    public static ResolveTicketError? CheckAssignmentAndStatus(Ticket ticket, long agentId)
    {
        if (ticket.AssignedToId != agentId) return ResolveTicketError.NotFound;
        return ticket.StatusId == TicketStatus.InProgress ? null : ResolveTicketError.NotInProgress;
    }
}
