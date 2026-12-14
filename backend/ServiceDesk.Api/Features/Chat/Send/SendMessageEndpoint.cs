using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Chat.Send;

namespace ServiceDesk.Api.Features.Chat.Send;

internal static class SendMessageEndpoint
{
    public static void MapSendMessage(this RouteGroupBuilder api) =>
        api.MapPost("/tickets/{id:long}/messages", async (long id, SendMessageRequest request, ClaimsPrincipal user, ISender sender, RealtimePublisher publisher) =>
        {
            var result = await sender.Send(new SendMessageCommand(id, request.Content, user.ToAuthenticatedUser()));
            if (result.Error == SendMessageError.NotFound) return Results.NotFound();
            if (result.Error == SendMessageError.Forbidden) return Results.Forbid();
            if (result.Error == SendMessageError.Closed) return Results.Conflict(new { message = "Resolved tickets cannot receive new messages." });
            if (result.Error == SendMessageError.Cancelled) return Results.Conflict(new { message = "Cancelled tickets cannot receive new messages." });
            if (result.Error == SendMessageError.InvalidMessage)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["content"] = ["Message must contain 1–2000 characters."] });

            var change = result.Value;
            await publisher.PublishAsync(ChatEventRoutes.Sent(change));
            return Results.Ok(change.Message);
        });
}
