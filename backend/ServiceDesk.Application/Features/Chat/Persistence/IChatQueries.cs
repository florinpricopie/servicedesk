using ServiceDesk.Application.Features.Chat.Models;

namespace ServiceDesk.Application.Features.Chat.Persistence;

public interface IChatQueries
{
    // The caller must first authorize the conversation's participants.
    Task<IReadOnlyList<MessageDto>> ListMessagesAsync(long ticketId, CancellationToken cancellationToken);
}
