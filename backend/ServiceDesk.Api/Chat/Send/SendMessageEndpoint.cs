using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using ServiceDesk.Application.Features.Chat.Results;
using ServiceDesk.Application.Features.Chat.Send;

namespace ServiceDesk;

internal static class SendMessageEndpoint
{
    public static void MapSendMessage(this RouteGroupBuilder api) =>
        api.MapPost("/tickets/{id:long}/messages", async (long id, SendMessageRequest request, ClaimsPrincipal user, ISender sender, IHubContext<TicketHub> hub) =>
        {
            var result = await sender.Send(new SendMessageCommand(id, request.Content, user));
            if (result.Error == ChatError.NotFound) return Results.NotFound();
            if (result.Error == ChatError.Forbidden) return Results.Forbid();
            if (result.Error == ChatError.Closed) return Results.Conflict(new { message = "Resolved tickets cannot receive new messages." });
            if (result.Error == ChatError.InvalidMessage)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["content"] = ["Message must contain 1–2000 characters."] });

            var change = result.Value!;
            await hub.Clients.Group(TicketGroups.Ticket(id)).SendAsync("MessageCreated", change.Message);
            await hub.Clients.Group(TicketGroups.User(change.TargetUserId)).SendAsync("NotificationCreated", change.Notification);
            return Results.Ok(change.Message);
        });
}
