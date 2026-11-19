using ServiceDesk.Domain;

namespace ServiceDesk.Application.Abstractions.Persistence;

public interface IMessageRepository
{
    void Insert(TicketMessage message);
}
