using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.IntegrationTests.Support;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Notifications.MarkRead;

public sealed class MarkNotificationReadTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Notifications_are_private_and_marking_read_is_idempotent()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var outsider = await Fixture.CreateUserAsync("Client");
        var agent = await Fixture.CreateUserAsync("Agent");
        using var anonymous = Fixture.AnonymousClient();
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var outsiderClient = await Fixture.ClientForAsync(outsider);
        using var agentClient = await Fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        using var ownerNotifications = await ownerClient.GetAsync("/api/notifications", TestCancellation);
        var notification = Assert.Single((await ownerNotifications.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!);
        Assert.Null(notification.ReadAt);
        using var outsiderNotifications = await outsiderClient.GetAsync("/api/notifications", TestCancellation);
        Assert.Empty((await outsiderNotifications.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!);
        using var anonymousRead = await anonymous.PostAsync($"/api/notifications/{notification.Id}/read", null, TestCancellation);
        using var outsiderRead = await outsiderClient.PostAsync($"/api/notifications/{notification.Id}/read", null, TestCancellation);
        using var missingRead = await ownerClient.PostAsync($"/api/notifications/{long.MaxValue}/read", null, TestCancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingRead.StatusCode);

        using var firstRead = await ownerClient.PostAsync($"/api/notifications/{notification.Id}/read", null, TestCancellation);
        Assert.Equal(HttpStatusCode.NoContent, firstRead.StatusCode);
        using var firstList = await ownerClient.GetAsync("/api/notifications", TestCancellation);
        var firstState = Assert.Single((await firstList.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!);
        Assert.NotNull(firstState.ReadAt);
        using var secondRead = await ownerClient.PostAsync($"/api/notifications/{notification.Id}/read", null, TestCancellation);
        Assert.Equal(HttpStatusCode.NoContent, secondRead.StatusCode);
        using var secondList = await ownerClient.GetAsync("/api/notifications", TestCancellation);
        var secondState = Assert.Single((await secondList.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!);
        Assert.Equal(firstState.ReadAt, secondState.ReadAt);
    }

    [Fact]
    public async Task Concurrent_mark_read_preserves_timestamp_committed_while_request_waits()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        using var client = await Fixture.ClientForAsync(owner);
        var ticket = await CreateTicketAsync(client);
        var notificationId = Assert.Single(await Fixture.AddNotificationsAsync(
            owner.Id, ticket.Id, 1, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        var firstReadAt = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync(TestCancellation);
        await using var transaction = await connection.BeginTransactionAsync(TestCancellation);
        await using (var firstRead = new NpgsqlCommand("""
            UPDATE "Notifications" SET "ReadAt" = @readAt WHERE "Id" = @id AND "UserId" = @userId
            """, connection, transaction))
        {
            firstRead.Parameters.AddWithValue("readAt", firstReadAt);
            firstRead.Parameters.AddWithValue("id", notificationId);
            firstRead.Parameters.AddWithValue("userId", owner.Id);
            Assert.Equal(1, await firstRead.ExecuteNonQueryAsync(TestCancellation));
        }

        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", connection, transaction);
        var blockerPid = (int)(await pidCommand.ExecuteScalarAsync(TestCancellation))!;
        var competingRead = client.PostAsync($"/api/notifications/{notificationId}/read", null, TestCancellation);
        try
        {
            await WaitForBlockedRequestAsync(Fixture.ConnectionString, blockerPid);
        }
        finally
        {
            await transaction.CommitAsync(TestCancellation);
        }

        using var response = await competingRead;
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var list = await client.GetAsync("/api/notifications", TestCancellation);
        var notifications = (await list.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!;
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
