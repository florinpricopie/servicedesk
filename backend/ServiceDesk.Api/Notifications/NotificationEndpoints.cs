namespace ServiceDesk;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapListNotifications();
        api.MapMarkNotificationRead();
    }
}
