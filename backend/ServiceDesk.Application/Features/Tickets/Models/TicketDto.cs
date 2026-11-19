using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Models;

public sealed record TicketDto(
    long Id,
    string Title,
    string Description,
    string Category,
    string Priority,
    TicketStatus StatusId,
    DateTime CreatedAt,
    long CreatedById,
    string CreatedByName,
    long? AssignedToId,
    string? AssignedToName)
{
    // Transitional compatibility for clients deployed before numeric status IDs.
    public string Status => TicketStatuses.Code(StatusId);
}
