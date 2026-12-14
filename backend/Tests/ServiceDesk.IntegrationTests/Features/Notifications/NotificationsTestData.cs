using Microsoft.EntityFrameworkCore;
using ServiceDesk.IntegrationTests.Support;
using ServiceDesk.Domain;

namespace ServiceDesk.IntegrationTests.Features.Notifications;

internal static class NotificationsTestData
{
    public static async Task<long[]> AddNotificationsAsync(this PostgresApiFixture fixture, long userId, long ticketId, int count, DateTime firstCreatedAt)
    {
        await using var db = fixture.OpenDatabase();
        var items = Enumerable.Range(0, count).Select(index => new Notification
        {
            UserId = userId, TicketId = ticketId, Message = $"Notification {index}", CreatedAt = firstCreatedAt.AddMinutes(index)
        }).ToArray();
        db.Notifications.AddRange(items);
        await db.SaveChangesAsync();
        return items.Select(item => item.Id).ToArray();
    }
}
