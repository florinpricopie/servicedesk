using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Chat.Persistence;

public interface IMessageRepository
{
    void Insert(TicketMessage message);
}
