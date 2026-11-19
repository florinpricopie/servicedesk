using ServiceDesk.Application.Features.Chat.Models;

namespace ServiceDesk.Application.Features.Chat;

public interface IChatQueries
{
    Task<ConversationParticipants?> FindParticipantsAsync(long ticketId, CancellationToken cancellationToken);

    // The caller must first authorize the conversation's participants.
    Task<IReadOnlyList<MessageDto>> ListMessagesAsync(long ticketId, CancellationToken cancellationToken);
}
