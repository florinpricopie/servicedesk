using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Api.Realtime;

internal sealed record RealtimeDelivery(string Group, string Event, object Payload)
{
    internal static RealtimeDelivery TicketUpdated(string group, TicketDto ticket) =>
        new(group, "TicketUpdated", ticket);

    internal static RealtimeDelivery TicketRemoved(string group, long ticketId) =>
        new(group, "TicketRemoved", ticketId);

    internal static RealtimeDelivery MessageCreated(string group, MessageDto message) =>
        new(group, "MessageCreated", message);

    internal static RealtimeDelivery NotificationCreated(string group, NotificationDto notification) =>
        new(group, "NotificationCreated", notification);
}
