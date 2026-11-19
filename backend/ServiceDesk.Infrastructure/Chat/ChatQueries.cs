using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Chat;
using ServiceDesk.Application.Features.Chat.Models;

namespace ServiceDesk.Infrastructure.Chat;

public sealed class ChatQueries(AppDbContext db) : IChatQueries
{
    public Task<ConversationParticipants?> FindParticipantsAsync(long ticketId, CancellationToken cancellationToken) =>
        db.Tickets.AsNoTracking().Where(ticket => ticket.Id == ticketId)
            .Select(ticket => new ConversationParticipants(ticket.CreatedById, ticket.AssignedToId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<MessageDto>> ListMessagesAsync(long ticketId, CancellationToken cancellationToken) =>
        await db.Messages.AsNoTracking().Where(message => message.TicketId == ticketId)
            .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id)
            .Select(message => new MessageDto(
                message.Id, message.TicketId, message.AuthorId, message.Author.Name, message.Content, message.CreatedAt))
            .ToListAsync(cancellationToken);
}
