using MediatR;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Chat.Persistence;
using ServiceDesk.Application.Features.Tickets.Contracts;

namespace ServiceDesk.Application.Features.Chat.List;

using ListMessagesResult = Result<IReadOnlyList<MessageDto>, ListMessagesError>;

internal sealed class ListMessagesHandler(ITicketConversations tickets, IChatQueries chat)
    : IRequestHandler<ListMessagesQuery, ListMessagesResult>
{
    public async Task<ListMessagesResult> Handle(ListMessagesQuery request, CancellationToken cancellationToken)
    {
        var participants = await tickets.FindAsync(request.TicketId, cancellationToken);
        if (participants is null) return ListMessagesResult.Failure(ListMessagesError.NotFound);
        if (!ConversationAccess.CanRead(participants, request.User)) return ListMessagesResult.Failure(ListMessagesError.Forbidden);

        var items = await chat.ListMessagesAsync(request.TicketId, cancellationToken);
        return ListMessagesResult.Success(items);
    }
}
