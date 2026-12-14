using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Tickets.Get;

namespace ServiceDesk.Api.Features.Tickets.Get;

internal static class GetTicketEndpoint
{
    public static void MapGetTicket(this RouteGroupBuilder api) =>
        api.MapGet("/tickets/{id:long}", async (long id, ClaimsPrincipal user, ISender sender) =>
        {
            var ticket = await sender.Send(new GetTicketQuery(id, user.ToAuthenticatedUser()));
            return ticket is null ? Results.NotFound() : Results.Ok(ticket);
        });
}
