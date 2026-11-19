using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Chat.List;
using ServiceDesk.Application.Features.Chat.Results;

namespace ServiceDesk;

internal static class ListMessagesEndpoint
{
    public static void MapListMessages(this RouteGroupBuilder api) =>
        api.MapGet("/tickets/{id:long}/messages", async (long id, ClaimsPrincipal user, ISender sender) =>
        {
            var result = await sender.Send(new ListMessagesQuery(id, user));
            if (result.Error == ChatError.NotFound) return Results.NotFound();
            if (result.Error == ChatError.Forbidden) return Results.Forbid();
            return Results.Ok(result.Value);
        });
}
