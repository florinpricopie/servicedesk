using MediatR;

namespace ServiceDesk.Application.Features.Chat.Access;

public sealed class CanJoinTicketHandler(IChatQueries chat) : IRequestHandler<CanJoinTicketQuery, bool>
{
    public async Task<bool> Handle(CanJoinTicketQuery request, CancellationToken cancellationToken)
    {
        var participants = await chat.FindParticipantsAsync(request.TicketId, cancellationToken);
        return participants is not null && ConversationAccess.CanChat(participants, request.User);
    }
}
