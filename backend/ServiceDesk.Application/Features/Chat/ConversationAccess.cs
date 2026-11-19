using System.Security.Claims;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Chat;

public static class ConversationAccess
{
    public static bool CanChat(Ticket ticket, ClaimsPrincipal principal) =>
        CanChat(ticket.CreatedById, ticket.AssignedToId, principal);

    public static bool CanChat(ConversationParticipants participants, ClaimsPrincipal principal) =>
        CanChat(participants.CreatedById, participants.AssignedToId, principal);

    private static bool CanChat(long createdById, long? assignedToId, ClaimsPrincipal principal)
    {
        var userId = CurrentUser.Id(principal);
        return assignedToId is not null &&
            ((principal.IsInRole("Client") && createdById == userId) ||
             (principal.IsInRole("Agent") && assignedToId == userId));
    }
}
