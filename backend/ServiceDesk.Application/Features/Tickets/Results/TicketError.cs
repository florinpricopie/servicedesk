namespace ServiceDesk.Application.Features.Tickets.Results;

public enum TicketError
{
    Forbidden,
    InvalidTicket,
    NoCredits,
    Unavailable,
    InvalidStatus,
    NotFound,
    NotInProgress
}
