using ServiceDesk.Domain;

namespace ServiceDesk.Application.Abstractions.Persistence;

public interface INotificationRepository
{
    // Read-only results are detached; use an explicit write operation to change them.
    Task<IReadOnlyList<Notification>> ListByUserAsync(long userId, CancellationToken cancellationToken);
    void Insert(Notification notification);

    // Executes immediately and returns true when the notification belongs to the user,
    // including when it was already read. An existing read timestamp is preserved.
    Task<bool> MarkReadAsync(long notificationId, long userId, DateTime readAt, CancellationToken cancellationToken);
}
