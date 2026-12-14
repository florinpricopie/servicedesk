using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Contracts;

public sealed record TicketConversation(long CreatedById, long? AssignedToId, TicketStatus Status);
