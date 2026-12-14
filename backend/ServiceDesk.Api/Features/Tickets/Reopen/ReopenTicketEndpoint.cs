using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Tickets.Reopen;

namespace ServiceDesk.Api.Features.Tickets.Reopen;

internal static class ReopenTicketEndpoint
{
    public static void MapReopenTicket(this RouteGroupBuilder api) =>
        api.MapPost("/tickets/{id:long}/reopen", async (long id, ClaimsPrincipal user, ISender sender, RealtimePublisher publisher, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ReopenTicketCommand(id, user.ToAuthenticatedUser()), cancellationToken);
            if (result.Error == ReopenTicketError.Forbidden) return Results.Forbid();
            if (result.Error == ReopenTicketError.NotFound) return Results.NotFound();
            if (result.Error == ReopenTicketError.NotResolved) return Results.Conflict(new { message = "Only resolved tickets can be reopened." });

            var change = result.Value;
            await publisher.PublishAsync(TicketEventRoutes.Reopened(change));
            return Results.Ok(change.Ticket);
        });
}
