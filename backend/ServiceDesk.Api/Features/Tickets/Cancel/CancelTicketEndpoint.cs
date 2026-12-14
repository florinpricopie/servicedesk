using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Tickets.Cancel;

namespace ServiceDesk.Api.Features.Tickets.Cancel;

internal static class CancelTicketEndpoint
{
    public static void MapCancelTicket(this RouteGroupBuilder api) =>
        api.MapPost("/tickets/{id:long}/cancel", async (long id, ClaimsPrincipal user, ISender sender, RealtimePublisher publisher, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new CancelTicketCommand(id, user.ToAuthenticatedUser()), cancellationToken);
            if (result.Error == CancelTicketError.Forbidden) return Results.Forbid();
            if (result.Error == CancelTicketError.NotFound) return Results.NotFound();
            if (result.Error == CancelTicketError.NotCancellable) return Results.Conflict(new { message = "Only assigned in-progress tickets can be cancelled." });

            var change = result.Value;
            await publisher.PublishAsync(TicketEventRoutes.Cancelled(change));
            return Results.Ok(change.Ticket);
        });
}
