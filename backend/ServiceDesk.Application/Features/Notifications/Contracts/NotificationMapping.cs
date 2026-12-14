using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Notifications.Contracts;

internal static class NotificationMapping
{
    public static NotificationDto ToDto(this Notification notification) =>
        new(notification.Id, notification.TicketId, notification.Message, notification.CreatedAt, notification.ReadAt);
}
