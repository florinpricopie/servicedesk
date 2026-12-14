using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Tickets.Contracts;

namespace ServiceDesk.Application.Features.Chat;

internal static class ConversationAccess
{
    public static bool CanRead(TicketConversation ticket, AuthenticatedUser user) =>
        ticket.AssignedToId is not null &&
        ((user.Role == UserRole.Client && ticket.CreatedById == user.Id) ||
         (user.Role == UserRole.Agent && ticket.AssignedToId == user.Id));
}
