using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Results;
using static ServiceDesk.Api.Realtime.RealtimeDelivery;

namespace ServiceDesk.Api.Realtime;

internal static class TicketEventRoutes
{
    public static RealtimeDelivery[] Created(TicketDto ticket) =>
        [TicketUpdated(TicketGroups.Agents, ticket)];

    public static RealtimeDelivery[] Claimed(TicketChange change)
    {
        var ticket = change.Ticket;
        var agent = ticket.AssignedToId ?? throw new InvalidOperationException("A claimed ticket needs an agent.");
        var owner = TicketGroups.User(ticket.CreatedById);
        return [
            TicketRemoved(TicketGroups.Agents, ticket.Id),
            TicketUpdated(TicketGroups.User(agent), ticket),
            TicketUpdated(owner, ticket),
            NotificationCreated(owner, change.Notification)
        ];
    }

    public static RealtimeDelivery[] Resolved(TicketChange change)
    {
        var ticket = change.Ticket;
        var owner = TicketGroups.User(ticket.CreatedById);
        // Keep both subscriptions. A client in both groups may receive the update twice.
        return [
            TicketUpdated(TicketGroups.Ticket(ticket.Id), ticket),
            TicketUpdated(owner, ticket),
            NotificationCreated(owner, change.Notification)
        ];
    }

    public static RealtimeDelivery[] Reopened(TicketChange change) =>
        UpdateParticipants(change, clientReceivesNotification: true);

    public static RealtimeDelivery[] Cancelled(TicketChange change) =>
        UpdateParticipants(change, clientReceivesNotification: false);

    private static RealtimeDelivery[] UpdateParticipants(TicketChange change, bool clientReceivesNotification)
    {
        var ticket = change.Ticket;
        var agentId = ticket.AssignedToId ?? throw new InvalidOperationException("The ticket update requires an assigned agent.");
        var agent = TicketGroups.User(agentId);
        var client = TicketGroups.User(ticket.CreatedById);
        return [
            TicketUpdated(agent, ticket),
            TicketUpdated(client, ticket),
            NotificationCreated(clientReceivesNotification ? client : agent, change.Notification)
        ];
    }
}
