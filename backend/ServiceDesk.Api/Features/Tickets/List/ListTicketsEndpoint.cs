using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Tickets.List;

namespace ServiceDesk.Api.Features.Tickets.List;

internal static class ListTicketsEndpoint
{
    public static void MapListTickets(this RouteGroupBuilder api) =>
        api.MapGet("/tickets", async (ClaimsPrincipal user, ISender sender) =>
            Results.Ok(await sender.Send(new ListTicketsQuery(user.ToAuthenticatedUser()))));
}
