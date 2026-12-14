using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Cancel;

internal static class CancelTicketRules
{
    public static CancelTicketError? Validate(Ticket ticket, long clientId)
    {
        if (ticket.CreatedById != clientId) return CancelTicketError.NotFound;
        return ticket.StatusId == TicketStatus.InProgress && ticket.AssignedToId is not null
            ? null
            : CancelTicketError.NotCancellable;
    }
}
