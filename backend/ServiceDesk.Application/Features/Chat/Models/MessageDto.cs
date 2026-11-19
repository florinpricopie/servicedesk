namespace ServiceDesk.Application.Features.Chat.Models;

public sealed record MessageDto(long Id, long TicketId, long AuthorId, string AuthorName, string Content, DateTime CreatedAt);
