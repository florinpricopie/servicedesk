using ServiceDesk.Api.Features.Notifications.List;
using ServiceDesk.Api.Features.Notifications.MarkRead;

namespace ServiceDesk.Api.Features.Notifications;

internal static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapListNotifications();
        api.MapMarkNotificationRead();
    }
}
