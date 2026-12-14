using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets;

internal static class TicketMapping
{
    public static TicketDto ToDto(this Ticket ticket) =>
        ticket.ToDto(ticket.CreatedBy.Name);

    public static TicketDto ToDto(this Ticket ticket, string createdByName) =>
        new(ticket.Id, ticket.Title, ticket.Description, ticket.Category, ticket.Priority, ticket.StatusId,
            ticket.CreatedAt, ticket.CreatedById, createdByName, ticket.AssignedToId, ticket.AssignedTo?.Name);
}
