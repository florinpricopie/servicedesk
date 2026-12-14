using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Domain;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Realtime;

public sealed class TicketEventRoutesTests
{
    private static readonly TicketDto Ticket = new(7, "Title", "Help", "General", "High",
        TicketStatus.InProgress, DateTime.UnixEpoch, 11, "Client", 22, "Agent");
    private static readonly NotificationDto Notice = new(42, 7, "Updated", DateTime.UnixEpoch, null);

    [Fact]
    public void Creation_reaches_only_the_agent_queue()
    {
        var open = Ticket with { StatusId = TicketStatus.Open, AssignedToId = null, AssignedToName = null };
        var delivery = Assert.Single(TicketEventRoutes.Created(open));
        Assert.Equal(new RealtimeDelivery("agents", "TicketUpdated", open), delivery);
    }

    [Fact]
    public void Claim_removes_from_queue_before_private_updates()
    {
        var deliveries = TicketEventRoutes.Claimed(new TicketChange(Ticket, Notice));
        Assert.Equal(new RealtimeDelivery[]
        {
            new("agents", "TicketRemoved", 7L),
            new("user:22", "TicketUpdated", Ticket),
            new("user:11", "TicketUpdated", Ticket),
            new("user:11", "NotificationCreated", Notice)
        }, deliveries);
    }

    [Fact]
    public void Resolution_preserves_both_update_groups_but_keeps_notice_private()
    {
        var resolved = Ticket with { StatusId = TicketStatus.Resolved };
        var deliveries = TicketEventRoutes.Resolved(new TicketChange(resolved, Notice));
        Assert.Equal(new RealtimeDelivery[]
        {
            new("ticket:7", "TicketUpdated", resolved),
            new("user:11", "TicketUpdated", resolved),
            new("user:11", "NotificationCreated", Notice)
        }, deliveries);
    }

    [Theory]
    [InlineData(false, "user:11")]
    [InlineData(true, "user:22")]
    public void Reopen_and_cancel_update_both_participants_and_notify_only_the_other_participant(
        bool cancel, string recipient)
    {
        var ticket = Ticket with { StatusId = cancel ? TicketStatus.Cancelled : TicketStatus.InProgress };
        var change = new TicketChange(ticket, Notice);
        var deliveries = cancel ? TicketEventRoutes.Cancelled(change) : TicketEventRoutes.Reopened(change);
        Assert.Equal(new RealtimeDelivery[]
        {
            new("user:22", "TicketUpdated", ticket),
            new("user:11", "TicketUpdated", ticket),
            new(recipient, "NotificationCreated", Notice)
        }, deliveries);
    }
}
