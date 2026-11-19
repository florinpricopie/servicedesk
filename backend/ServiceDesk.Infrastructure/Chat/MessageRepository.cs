using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Chat;

public sealed class MessageRepository(AppDbContext db) : IMessageRepository
{
    public void Insert(TicketMessage message) => db.Messages.Add(message);
}
