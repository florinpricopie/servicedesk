using ServiceDesk.Application.Features.Notifications.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Notifications;

public static class NotificationMapping
{
    public static NotificationDto ToDto(this Notification notification) =>
        new(notification.Id, notification.TicketId, notification.Message, notification.CreatedAt, notification.ReadAt);
}
