using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Notifications.List;

namespace ServiceDesk.Api.Features.Notifications.List;

internal static class ListNotificationsEndpoint
{
    public static void MapListNotifications(this RouteGroupBuilder api) =>
        api.MapGet("/notifications", async (ClaimsPrincipal user, ISender sender) =>
            Results.Ok(await sender.Send(new ListNotificationsQuery(user.ToAuthenticatedUser()))));
}
