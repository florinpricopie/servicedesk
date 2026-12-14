using ServiceDesk.Application.Features.Chat.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Chat;

internal sealed class MessageRepository(AppDbContext db) : IMessageRepository
{
    public void Insert(TicketMessage message) => db.Messages.Add(message);
}
