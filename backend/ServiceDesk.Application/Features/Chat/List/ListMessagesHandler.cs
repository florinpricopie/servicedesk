using MediatR;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Chat.Results;

namespace ServiceDesk.Application.Features.Chat.List;

public sealed class ListMessagesHandler(IChatQueries chat)
    : IRequestHandler<ListMessagesQuery, ChatResult<IReadOnlyList<MessageDto>>>
{
    public async Task<ChatResult<IReadOnlyList<MessageDto>>> Handle(ListMessagesQuery request, CancellationToken cancellationToken)
    {
        var participants = await chat.FindParticipantsAsync(request.TicketId, cancellationToken);
        if (participants is null) return ChatResult<IReadOnlyList<MessageDto>>.Failure(ChatError.NotFound);
        if (!ConversationAccess.CanChat(participants, request.User)) return ChatResult<IReadOnlyList<MessageDto>>.Failure(ChatError.Forbidden);

        var items = await chat.ListMessagesAsync(request.TicketId, cancellationToken);
        return ChatResult<IReadOnlyList<MessageDto>>.Success(items);
    }
}
