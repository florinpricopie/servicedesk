using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Chat.Send;

using PreparedMessage = Result<TicketMessage, SendMessageError>;

internal static class SendMessageRules
{
    public static PreparedMessage Prepare(TicketConversation ticket, SendMessageCommand request)
    {
        if (!ConversationAccess.CanRead(ticket, request.User))
            return PreparedMessage.Failure(SendMessageError.Forbidden);
        if (ticket.Status == TicketStatus.Resolved)
            return PreparedMessage.Failure(SendMessageError.Closed);
        if (ticket.Status == TicketStatus.Cancelled)
            return PreparedMessage.Failure(SendMessageError.Cancelled);

        var content = request.Content?.Trim();
        if (string.IsNullOrEmpty(content) || content.Length > 2000)
            return PreparedMessage.Failure(SendMessageError.InvalidMessage);

        return PreparedMessage.Success(new TicketMessage
        {
            TicketId = request.TicketId,
            AuthorId = request.User.Id,
            Content = content
        });
    }
}
