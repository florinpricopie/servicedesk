using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Infrastructure.Features.Notifications;
using ServiceDesk.Infrastructure;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Notifications.List;

public sealed class ListNotificationsTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Notification_list_returns_the_latest_100_for_the_current_user()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var outsider = await Fixture.CreateUserAsync("Client");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        var ticket = await CreateTicketAsync(ownerClient);
        var firstCreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var ownerIds = await Fixture.AddNotificationsAsync(owner.Id, ticket.Id, 105, firstCreatedAt);
        // Newer notifications for another user must not consume this user's limit.
        await Fixture.AddNotificationsAsync(outsider.Id, ticket.Id, 101, firstCreatedAt.AddDays(1));

        using var response = await ownerClient.GetAsync("/api/notifications", TestCancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var notifications = (await response.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation))!;
        Assert.Equal(100, notifications.Length);
        Assert.Equal(ownerIds.TakeLast(100).Reverse(), notifications.Select(item => item.Id));
        Assert.True(notifications.Zip(notifications.Skip(1), (previous, next) => previous.CreatedAt > next.CreatedAt).All(ordered => ordered));
    }

    [Fact]
    public async Task Notification_repository_returns_read_only_entities_without_tracking()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        using var client = await Fixture.ClientForAsync(owner);
        var ticket = await CreateTicketAsync(client);
        var notificationId = Assert.Single(await Fixture.AddNotificationsAsync(
            owner.Id, ticket.Id, 1, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        var results = await new NotificationRepository(db).ListByUserAsync(owner.Id, CancellationToken.None);

        Assert.Equal(notificationId, Assert.Single(results).Id);
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
