using Microsoft.EntityFrameworkCore;
using ServiceDesk.IntegrationTests.Support;

namespace ServiceDesk.IntegrationTests.Features.Chat;

internal static class ChatTestData
{
    public static async Task RejectChatNotificationsAsync(this PostgresApiFixture fixture, bool reject)
    {
        await using var db = fixture.OpenDatabase();
        // Fail the notification insert inside the disposable database only.
        var sql = reject
            ? "ALTER TABLE \"Notifications\" ADD CONSTRAINT \"Regression_Reject_Chat\" CHECK (\"Message\" <> 'You have a new message on your ticket.') NOT VALID"
            : "ALTER TABLE \"Notifications\" DROP CONSTRAINT \"Regression_Reject_Chat\"";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public static async Task SetMessageDatesInReverseAsync(this PostgresApiFixture fixture, long ticketId, params long[] messageIds)
    {
        await using var db = fixture.OpenDatabase();
        var messages = await db.Messages.Where(message => message.TicketId == ticketId && messageIds.Contains(message.Id)).ToListAsync();
        // Update rows in reverse order so insertion order cannot stand in for the ID tie-breaker.
        foreach (var id in messageIds.Reverse())
        {
            messages.Single(message => message.Id == id).CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            await db.SaveChangesAsync();
        }
    }
}
