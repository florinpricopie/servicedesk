using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Tickets.Claim;

namespace ServiceDesk.Api.Features.Tickets.Claim;

internal static class ClaimTicketEndpoint
{
    public static void MapClaimTicket(this RouteGroupBuilder api) =>
        api.MapPost("/tickets/{id:long}/assign", async (long id, ClaimsPrincipal user, ISender sender, RealtimePublisher publisher) =>
        {
            var result = await sender.Send(new ClaimTicketCommand(id, user.ToAuthenticatedUser()));
            if (result.Error == ClaimTicketError.Forbidden) return Results.Forbid();
            if (result.Error == ClaimTicketError.Unavailable) return Results.Conflict(new { message = "This ticket is no longer available." });
            var change = result.Value;
            var dto = change.Ticket;
            await publisher.PublishAsync(TicketEventRoutes.Claimed(change));
            return Results.Ok(dto);
        });
}
