using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Chat;

internal static class ChatMapping
{
    public static MessageDto ToDto(this TicketMessage message, string authorName) =>
        new(message.Id, message.TicketId, message.AuthorId, authorName, message.Content, message.CreatedAt);
}
