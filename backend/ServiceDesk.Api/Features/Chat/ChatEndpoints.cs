using ServiceDesk.Api.Features.Chat.List;
using ServiceDesk.Api.Features.Chat.Send;

namespace ServiceDesk.Api.Features.Chat;

internal static class ChatEndpoints
{
    public static void MapChatEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapListMessages();
        api.MapSendMessage();
    }
}
