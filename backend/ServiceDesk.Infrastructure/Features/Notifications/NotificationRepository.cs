using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Notifications.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Notifications;

internal sealed class NotificationRepository(AppDbContext db) : INotificationRepository
{
    public async Task<IReadOnlyList<Notification>> ListByUserAsync(long userId, CancellationToken cancellationToken) =>
        await db.Notifications.AsNoTracking().Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.CreatedAt).Take(100).ToListAsync(cancellationToken);

    public Notification Create(long userId, long ticketId, string message)
    {
        var notification = new Notification { UserId = userId, TicketId = ticketId, Message = message };
        db.Notifications.Add(notification);
        return notification;
    }

    public async Task<bool> MarkReadAsync(long notificationId, long userId, DateTime readAt, CancellationToken cancellationToken) =>
        await db.Notifications
            .Where(notification => notification.Id == notificationId && notification.UserId == userId)
            .ExecuteUpdateAsync(update => update.SetProperty(notification => notification.ReadAt,
                notification => notification.ReadAt ?? readAt), cancellationToken) > 0;
}
