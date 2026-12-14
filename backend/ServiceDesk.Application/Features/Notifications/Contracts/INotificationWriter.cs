using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Notifications.Contracts;

public interface INotificationWriter
{
    // The calling operation commits the notification together with its own changes.
    Notification Create(long userId, long ticketId, string message);
}
