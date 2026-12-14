using MediatR;
using ServiceDesk.Application.Features.Tickets.Contracts;

namespace ServiceDesk.Application.Features.Chat.Access;

internal sealed class CanJoinTicketHandler(ITicketConversations tickets) : IRequestHandler<CanJoinTicketQuery, bool>
{
    public async Task<bool> Handle(CanJoinTicketQuery request, CancellationToken cancellationToken)
    {
        var participants = await tickets.FindAsync(request.TicketId, cancellationToken);
        return participants is not null && ConversationAccess.CanRead(participants, request.User);
    }
}
