using System.Security.Claims;
using MediatR;
using ServiceDesk.Domain;
using Microsoft.AspNetCore.SignalR;
using ServiceDesk.Application.Features.Tickets.Resolve;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk;

internal static class ResolveTicketEndpoint
{
    public static void MapResolveTicket(this RouteGroupBuilder api) =>
        api.MapPatch("/tickets/{id:long}/status", async (long id, UpdateStatusRequest request, ClaimsPrincipal user, ISender sender, IHubContext<TicketHub> hub) =>
        {
            var result = await sender.Send(new ResolveTicketCommand(id, TicketStatuses.FromRequest(request.StatusId, request.Status), user));
            if (result.Error == TicketError.Forbidden) return Results.Forbid();
            if (result.Error == TicketError.InvalidStatus) return Results.BadRequest(new { message = "Only resolution is supported." });
            if (result.Error == TicketError.NotFound) return Results.NotFound();
            if (result.Error == TicketError.NotInProgress) return Results.Conflict(new { message = "Only in-progress tickets can be resolved." });
            var change = result.Value!;
            var dto = change.Ticket;
            await hub.Clients.Group(TicketGroups.Ticket(id)).SendAsync("TicketUpdated", dto);
            await hub.Clients.Group(TicketGroups.User(dto.CreatedById)).SendAsync("TicketUpdated", dto);
            await hub.Clients.Group(TicketGroups.User(dto.CreatedById)).SendAsync("NotificationCreated", change.Notification);
            return Results.Ok(dto);
        });
}
