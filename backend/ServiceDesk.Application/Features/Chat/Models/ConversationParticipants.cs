namespace ServiceDesk.Application.Features.Chat.Models;

public sealed record ConversationParticipants(long CreatedById, long? AssignedToId);
