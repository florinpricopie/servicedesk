using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Tickets.Resolve;

namespace ServiceDesk.Api.Features.Tickets.Resolve;

internal static class ResolveTicketEndpoint
{
    public static void MapResolveTicket(this RouteGroupBuilder api) =>
        api.MapPatch("/tickets/{id:long}/status", async (long id, UpdateStatusRequest request, ClaimsPrincipal user, ISender sender, RealtimePublisher publisher) =>
        {
            var result = await sender.Send(new ResolveTicketCommand(id, request.ToStatus(), user.ToAuthenticatedUser()));
            if (result.Error == ResolveTicketError.Forbidden) return Results.Forbid();
            if (result.Error == ResolveTicketError.InvalidStatus) return Results.BadRequest(new { message = "Only resolution is supported." });
            if (result.Error == ResolveTicketError.NotFound) return Results.NotFound();
            if (result.Error == ResolveTicketError.NotInProgress) return Results.Conflict(new { message = "Only in-progress tickets can be resolved." });
            var change = result.Value;
            var dto = change.Ticket;
            await publisher.PublishAsync(TicketEventRoutes.Resolved(change));
            return Results.Ok(dto);
        });
}
