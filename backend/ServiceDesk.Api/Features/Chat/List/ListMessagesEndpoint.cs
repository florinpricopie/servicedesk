using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Chat.List;

namespace ServiceDesk.Api.Features.Chat.List;

internal static class ListMessagesEndpoint
{
    public static void MapListMessages(this RouteGroupBuilder api) =>
        api.MapGet("/tickets/{id:long}/messages", async (long id, ClaimsPrincipal user, ISender sender) =>
        {
            var result = await sender.Send(new ListMessagesQuery(id, user.ToAuthenticatedUser()));
            if (result.Error == ListMessagesError.NotFound) return Results.NotFound();
            if (result.Error == ListMessagesError.Forbidden) return Results.Forbid();
            return Results.Ok(result.Value);
        });
}
