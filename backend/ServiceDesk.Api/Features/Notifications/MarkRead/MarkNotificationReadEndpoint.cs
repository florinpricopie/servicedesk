using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Notifications.MarkRead;

namespace ServiceDesk.Api.Features.Notifications.MarkRead;

internal static class MarkNotificationReadEndpoint
{
    public static void MapMarkNotificationRead(this RouteGroupBuilder api) =>
        api.MapPost("/notifications/{id:long}/read", async (long id, ClaimsPrincipal user, ISender sender) =>
            await sender.Send(new MarkNotificationReadCommand(id, user.ToAuthenticatedUser())) ? Results.NoContent() : Results.NotFound());
}
