using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Notifications.List;

namespace ServiceDesk;

internal static class ListNotificationsEndpoint
{
    public static void MapListNotifications(this RouteGroupBuilder api) =>
        api.MapGet("/notifications", async (ClaimsPrincipal user, ISender sender) =>
            Results.Ok(await sender.Send(new ListNotificationsQuery(user))));
}
