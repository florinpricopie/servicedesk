using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using ServiceDesk.Application.Features.Tickets.Create;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk;

internal static class CreateTicketEndpoint
{
    public static void MapCreateTicket(this RouteGroupBuilder api) =>
        api.MapPost("/tickets", async (CreateTicketRequest request, ClaimsPrincipal user, ISender sender, IHubContext<TicketHub> hub) =>
        {
            var result = await sender.Send(new CreateTicketCommand(request.Title, request.Description, request.Category, request.Priority, user));
            if (result.Error == TicketError.Forbidden) return Results.Forbid();
            if (result.Error == TicketError.InvalidTicket)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["ticket"] = ["Provide a title (1–120 characters), description (1–5000), and a valid category and priority."] });
            if (result.Error == TicketError.NoCredits) return Results.Conflict(new { message = "You have no support credits remaining." });
            var dto = result.Value!;
            await hub.Clients.Group("agents").SendAsync("TicketUpdated", dto);
            return Results.Created($"/api/tickets/{dto.Id}", dto);
        });
}
