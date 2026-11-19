using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Notifications;

public sealed class NotificationRepository(AppDbContext db) : INotificationRepository
{
    public async Task<IReadOnlyList<Notification>> ListByUserAsync(long userId, CancellationToken cancellationToken) =>
        await db.Notifications.AsNoTracking().Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.CreatedAt).Take(100).ToListAsync(cancellationToken);

    public void Insert(Notification notification) => db.Notifications.Add(notification);

    public async Task<bool> MarkReadAsync(long notificationId, long userId, DateTime readAt, CancellationToken cancellationToken) =>
        await db.Notifications
            .Where(notification => notification.Id == notificationId && notification.UserId == userId)
            .ExecuteUpdateAsync(update => update.SetProperty(notification => notification.ReadAt,
                notification => notification.ReadAt ?? readAt), cancellationToken) > 0;
}
