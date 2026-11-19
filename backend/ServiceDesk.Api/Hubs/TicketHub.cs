using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MediatR;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Chat.Access;

namespace ServiceDesk;

public static class TicketGroups
{
    public static string Ticket(long id) => $"ticket:{id}";
    public static string User(long id) => $"user:{id}";
}

[Authorize]
public sealed class TicketHub(ISender sender) : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, TicketGroups.User(CurrentUser.Id(Context.User!)));
        if (Context.User!.IsInRole("Agent")) await Groups.AddToGroupAsync(Context.ConnectionId, "agents");
        await base.OnConnectedAsync();
    }

    public async Task JoinTicket(long id)
    {
        if (!await sender.Send(new CanJoinTicketQuery(id, Context.User!))) throw new HubException("Ticket chat access denied.");
        await Groups.AddToGroupAsync(Context.ConnectionId, TicketGroups.Ticket(id));
    }

    public Task LeaveTicket(long id) => Groups.RemoveFromGroupAsync(Context.ConnectionId, TicketGroups.Ticket(id));
}
