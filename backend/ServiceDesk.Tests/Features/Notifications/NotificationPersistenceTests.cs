using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.Application.Features.Notifications.Models;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.Notifications;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Notifications;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class NotificationPersistenceTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Notification_repository_returns_read_only_entities_without_tracking()
    {
        var owner = await fixture.CreateUserAsync("Client");
        using var client = await fixture.ClientForAsync(owner);
        var ticket = await CreateTicketAsync(client);
        var notificationId = Assert.Single(await fixture.AddNotificationsAsync(
            owner.Id, ticket.Id, 1, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        var results = await new NotificationRepository(db).ListByUserAsync(owner.Id, CancellationToken.None);

        Assert.Equal(notificationId, Assert.Single(results).Id);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Concurrent_mark_read_preserves_timestamp_committed_while_request_waits()
    {
        var owner = await fixture.CreateUserAsync("Client");
        using var client = await fixture.ClientForAsync(owner);
        var ticket = await CreateTicketAsync(client);
        var notificationId = Assert.Single(await fixture.AddNotificationsAsync(
            owner.Id, ticket.Id, 1, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        var firstReadAt = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var firstRead = new NpgsqlCommand("""
            UPDATE "Notifications" SET "ReadAt" = @readAt WHERE "Id" = @id AND "UserId" = @userId
            """, connection, transaction))
        {
            firstRead.Parameters.AddWithValue("readAt", firstReadAt);
            firstRead.Parameters.AddWithValue("id", notificationId);
            firstRead.Parameters.AddWithValue("userId", owner.Id);
            Assert.Equal(1, await firstRead.ExecuteNonQueryAsync());
        }

        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", connection, transaction);
        var blockerPid = (int)(await pidCommand.ExecuteScalarAsync())!;
        var competingRead = client.PostAsync($"/api/notifications/{notificationId}/read", null);
        try
        {
            await WaitForBlockedRequestAsync(fixture.ConnectionString, blockerPid);
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await competingRead;
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var list = await client.GetAsync("/api/notifications");
        var notifications = (await list.Content.ReadFromJsonAsync<NotificationDto[]>())!;
        Assert.Equal<DateTime?>(firstReadAt, Assert.Single(notifications).ReadAt);
    }

    private static async Task WaitForBlockedRequestAsync(string connectionString, int blockerPid)
    {
        await using var observer = new NpgsqlConnection(connectionString);
        await observer.OpenAsync();
        await using var blocked = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE @blocker = ANY(pg_blocking_pids(pid)))", observer);
        blocked.Parameters.AddWithValue("blocker", blockerPid);
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(10))
        {
            if ((bool)(await blocked.ExecuteScalarAsync())!) return;
            await Task.Delay(50);
        }

        Assert.Fail("The notification request did not block on the competing PostgreSQL transaction.");
    }
}
