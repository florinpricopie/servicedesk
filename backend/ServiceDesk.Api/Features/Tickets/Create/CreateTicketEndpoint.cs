using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Tickets.Create;

namespace ServiceDesk.Api.Features.Tickets.Create;

internal static class CreateTicketEndpoint
{
    public static void MapCreateTicket(this RouteGroupBuilder api) =>
        api.MapPost("/tickets", async (CreateTicketRequest request, ClaimsPrincipal user, ISender sender, RealtimePublisher publisher) =>
        {
            var result = await sender.Send(new CreateTicketCommand(request.Title, request.Description, request.Category, request.Priority, user.ToAuthenticatedUser()));
            if (result.Error == CreateTicketError.Forbidden) return Results.Forbid();
            if (result.Error == CreateTicketError.InvalidTicket)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["ticket"] = ["Provide a title (1–120 characters), description (1–5000), and a valid category and priority."] });
            if (result.Error == CreateTicketError.NoCredits) return Results.Conflict(new { message = "You have no support credits remaining." });
            var dto = result.Value;
            await publisher.PublishAsync(TicketEventRoutes.Created(dto));
            return Results.Created($"/api/tickets/{dto.Id}", dto);
        });
}
