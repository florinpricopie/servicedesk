using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Notifications.Persistence;

public interface INotificationRepository : INotificationWriter
{
    // Read-only results are detached; use an explicit write operation to change them.
    Task<IReadOnlyList<Notification>> ListByUserAsync(long userId, CancellationToken cancellationToken);

    // Executes immediately and returns true when the notification belongs to the user,
    // including when it was already read. An existing read timestamp is preserved.
    Task<bool> MarkReadAsync(long notificationId, long userId, DateTime readAt, CancellationToken cancellationToken);
}
