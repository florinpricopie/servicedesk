using Microsoft.EntityFrameworkCore;
using ServiceDesk.IntegrationTests.Support;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.IntegrationTests.Features.Tickets;

internal static class TicketsTestData
{
    public static async Task RejectRollbackTestTicketsAsync(this PostgresApiFixture fixture, bool reject)
    {
        await using var db = fixture.OpenDatabase();
        // A test-only constraint forces SaveChanges to fail after the debit has executed.
        var sql = reject
            ? "ALTER TABLE \"Tickets\" ADD CONSTRAINT \"Regression_Reject_Insert\" CHECK (\"Title\" <> 'Force rollback test')"
            : "ALTER TABLE \"Tickets\" DROP CONSTRAINT \"Regression_Reject_Insert\"";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public static async Task RejectTicketLifecycleNotificationsAsync(this PostgresApiFixture fixture, bool reject)
    {
        await using var db = fixture.OpenDatabase();
        // Existing notifications are retained; new ticket status notifications fail.
        var sql = reject
            ? """
                ALTER TABLE "Notifications" ADD CONSTRAINT "Regression_Reject_Ticket_Lifecycle"
                CHECK ("Message" NOT LIKE '% picked up your ticket.' AND "Message" NOT IN (
                    'Your ticket has been resolved.', 'Your ticket has been reopened.', 'The client cancelled your ticket.'
                )) NOT VALID
                """
            : "ALTER TABLE \"Notifications\" DROP CONSTRAINT \"Regression_Reject_Ticket_Lifecycle\"";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public static async Task SetTicketDatesAsync(this PostgresApiFixture fixture, params long[] ticketIds)
    {
        await using var db = fixture.OpenDatabase();
        var tickets = await db.Tickets.Where(ticket => ticketIds.Contains(ticket.Id)).ToListAsync();
        for (var i = 0; i < ticketIds.Length; i++)
        {
            var ticket = tickets.Single(item => item.Id == ticketIds[i]);
            ticket.CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(i);
        }
        await db.SaveChangesAsync();
    }

    public static async Task<(long? AssignedToId, string Status, int NotificationCount)> AssignmentStateAsync(this PostgresApiFixture fixture, long ticketId)
    {
        await using var db = fixture.OpenDatabase();
        var ticket = await db.Tickets.AsNoTracking().SingleAsync(ticket => ticket.Id == ticketId);
        var notificationCount = await db.Notifications.CountAsync(notification => notification.TicketId == ticketId);
        return (ticket.AssignedToId, TicketStatuses.Code(ticket.StatusId), notificationCount);
    }
}
