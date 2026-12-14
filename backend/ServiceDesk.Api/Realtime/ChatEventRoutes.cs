using ServiceDesk.Application.Features.Chat.Send;
using static ServiceDesk.Api.Realtime.RealtimeDelivery;

namespace ServiceDesk.Api.Realtime;

internal static class ChatEventRoutes
{
    public static RealtimeDelivery[] Sent(MessageChange change) =>
    [
        MessageCreated(TicketGroups.Ticket(change.Message.TicketId), change.Message),
        NotificationCreated(TicketGroups.User(change.TargetUserId), change.Notification)
    ];
}
