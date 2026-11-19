namespace ServiceDesk;

public static class ChatEndpoints
{
    public static void MapChatEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapListMessages();
        api.MapSendMessage();
    }
}
