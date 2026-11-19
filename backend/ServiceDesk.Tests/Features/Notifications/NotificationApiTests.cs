using System.Net;
using System.Net.Http.Json;
using ServiceDesk.Application.Features.Notifications.Models;
using ServiceDesk.Tests.Support;
using Xunit;
using static ServiceDesk.Tests.Support.TicketApiSupport;

namespace ServiceDesk.Tests.Features.Notifications;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class NotificationApiTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Notifications_are_private_and_marking_read_is_idempotent()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var outsider = await fixture.CreateUserAsync("Client");
        var agent = await fixture.CreateUserAsync("Agent");
        using var anonymous = fixture.AnonymousClient();
        using var ownerClient = await fixture.ClientForAsync(owner);
        using var outsiderClient = await fixture.ClientForAsync(outsider);
        using var agentClient = await fixture.ClientForAsync(agent);
        var ticket = await CreateTicketAsync(ownerClient);
        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);

        using var ownerNotifications = await ownerClient.GetAsync("/api/notifications");
        var notification = Assert.Single((await ownerNotifications.Content.ReadFromJsonAsync<NotificationDto[]>())!);
        Assert.Null(notification.ReadAt);
        using var outsiderNotifications = await outsiderClient.GetAsync("/api/notifications");
        Assert.Empty((await outsiderNotifications.Content.ReadFromJsonAsync<NotificationDto[]>())!);
        using var anonymousRead = await anonymous.PostAsync($"/api/notifications/{notification.Id}/read", null);
        using var outsiderRead = await outsiderClient.PostAsync($"/api/notifications/{notification.Id}/read", null);
        using var missingRead = await ownerClient.PostAsync($"/api/notifications/{long.MaxValue}/read", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingRead.StatusCode);

        using var firstRead = await ownerClient.PostAsync($"/api/notifications/{notification.Id}/read", null);
        Assert.Equal(HttpStatusCode.NoContent, firstRead.StatusCode);
        using var firstList = await ownerClient.GetAsync("/api/notifications");
        var firstState = Assert.Single((await firstList.Content.ReadFromJsonAsync<NotificationDto[]>())!);
        Assert.NotNull(firstState.ReadAt);
        using var secondRead = await ownerClient.PostAsync($"/api/notifications/{notification.Id}/read", null);
        Assert.Equal(HttpStatusCode.NoContent, secondRead.StatusCode);
        using var secondList = await ownerClient.GetAsync("/api/notifications");
        var secondState = Assert.Single((await secondList.Content.ReadFromJsonAsync<NotificationDto[]>())!);
        Assert.Equal(firstState.ReadAt, secondState.ReadAt);
    }

    [Fact]
    public async Task Notification_list_returns_the_latest_100_for_the_current_user()
    {
        var owner = await fixture.CreateUserAsync("Client");
        var outsider = await fixture.CreateUserAsync("Client");
        using var ownerClient = await fixture.ClientForAsync(owner);
        var ticket = await CreateTicketAsync(ownerClient);
        var firstCreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var ownerIds = await fixture.AddNotificationsAsync(owner.Id, ticket.Id, 105, firstCreatedAt);
        // Newer notifications for another user must not consume this user's limit.
        await fixture.AddNotificationsAsync(outsider.Id, ticket.Id, 101, firstCreatedAt.AddDays(1));

        using var response = await ownerClient.GetAsync("/api/notifications");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var notifications = (await response.Content.ReadFromJsonAsync<NotificationDto[]>())!;
        Assert.Equal(100, notifications.Length);
        Assert.Equal(ownerIds.TakeLast(100).Reverse(), notifications.Select(item => item.Id));
        Assert.True(notifications.Zip(notifications.Skip(1), (previous, next) => previous.CreatedAt > next.CreatedAt).All(ordered => ordered));
    }
}
