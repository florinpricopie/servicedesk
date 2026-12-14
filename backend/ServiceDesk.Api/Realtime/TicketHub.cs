using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Chat.Access;

namespace ServiceDesk.Api.Realtime;

[Authorize]
internal sealed class TicketHub(ISender sender) : Hub
{
    public const string Route = "/hubs/tickets";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User!.ToAuthenticatedUser();
        await Groups.AddToGroupAsync(Context.ConnectionId, TicketGroups.User(user.Id));
        if (user.Role == UserRole.Agent) await Groups.AddToGroupAsync(Context.ConnectionId, TicketGroups.Agents);
        await base.OnConnectedAsync();
    }

    public async Task JoinTicket(long id)
    {
        if (!await sender.Send(new CanJoinTicketQuery(id, Context.User!.ToAuthenticatedUser()))) throw new HubException("Ticket chat access denied.");
        await Groups.AddToGroupAsync(Context.ConnectionId, TicketGroups.Ticket(id));
    }

    public Task LeaveTicket(long id) => Groups.RemoveFromGroupAsync(Context.ConnectionId, TicketGroups.Ticket(id));
}
