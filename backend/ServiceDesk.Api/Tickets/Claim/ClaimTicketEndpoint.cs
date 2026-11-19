using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using ServiceDesk.Application.Features.Tickets.Claim;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk;

internal static class ClaimTicketEndpoint
{
    public static void MapClaimTicket(this RouteGroupBuilder api) =>
        api.MapPost("/tickets/{id:long}/assign", async (long id, ClaimsPrincipal user, ISender sender, IHubContext<TicketHub> hub) =>
        {
            var result = await sender.Send(new ClaimTicketCommand(id, user));
            if (result.Error == TicketError.Forbidden) return Results.Forbid();
            if (result.Error == TicketError.Unavailable) return Results.Conflict(new { message = "This ticket is no longer available." });
            var change = result.Value!;
            var dto = change.Ticket;
            await hub.Clients.Group("agents").SendAsync("TicketRemoved", dto.Id);
            await hub.Clients.Group(TicketGroups.User(dto.AssignedToId!.Value)).SendAsync("TicketUpdated", dto);
            await hub.Clients.Group(TicketGroups.User(dto.CreatedById)).SendAsync("TicketUpdated", dto);
            await hub.Clients.Group(TicketGroups.User(dto.CreatedById)).SendAsync("NotificationCreated", change.Notification);
            return Results.Ok(dto);
        });
}
