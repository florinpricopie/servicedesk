using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.SignalRTestSupport;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Chat.Workflows;

public sealed class ConversationTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Conversation_is_limited_to_participants_and_closes_to_new_messages_after_resolution()
    {
        var owner = await Fixture.CreateUserAsync("Client");
        var otherClient = await Fixture.CreateUserAsync("Client");
        var assignedAgent = await Fixture.CreateUserAsync("Agent");
        var otherAgent = await Fixture.CreateUserAsync("Agent");
        using var ownerClient = await Fixture.ClientForAsync(owner);
        using var outsiderClient = await Fixture.ClientForAsync(otherClient);
        using var agentClient = await Fixture.ClientForAsync(assignedAgent);
        using var otherAgentClient = await Fixture.ClientForAsync(otherAgent);
        var ticket = await CreateTicketAsync(ownerClient);
        var messagesPath = $"/api/tickets/{ticket.Id}/messages";

        using var ownerBeforeClaim = await ownerClient.GetAsync(messagesPath, TestCancellation);
        using var agentBeforeClaim = await agentClient.GetAsync(messagesPath, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, ownerBeforeClaim.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, agentBeforeClaim.StatusCode);

        using var claim = await agentClient.PostAsync($"/api/tickets/{ticket.Id}/assign", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        using var message = await ownerClient.PostAsJsonAsync(messagesPath, new { content = "  Please check this issue.  " }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, message.StatusCode);
        var sent = await message.Content.ReadFromJsonAsync<MessageDto>(TestCancellation);
        Assert.Equal("Please check this issue.", sent?.Content);
        Assert.Equal(owner.Id, sent?.AuthorId);

        using var agentMessages = await agentClient.GetAsync(messagesPath, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, agentMessages.StatusCode);
        var received = await agentMessages.Content.ReadFromJsonAsync<MessageDto[]>(TestCancellation);
        Assert.Single(received!);
        Assert.Equal(sent!.Id, received![0].Id);
        using var outsiderRead = await outsiderClient.GetAsync(messagesPath, TestCancellation);
        using var outsiderSend = await outsiderClient.PostAsJsonAsync(messagesPath, new { content = "Denied" }, TestCancellation);
        using var unassignedRead = await otherAgentClient.GetAsync(messagesPath, TestCancellation);
        using var unassignedSend = await otherAgentClient.PostAsJsonAsync(messagesPath, new { content = "Denied" }, TestCancellation);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderSend.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unassignedRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unassignedSend.StatusCode);

        using var ownerNotifications = await ownerClient.GetAsync("/api/notifications", TestCancellation);
        using var agentNotifications = await agentClient.GetAsync("/api/notifications", TestCancellation);
        var ownerItems = await ownerNotifications.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation);
        var agentItems = await agentNotifications.Content.ReadFromJsonAsync<NotificationDto[]>(TestCancellation);
        Assert.Single(ownerItems!);
        Assert.Single(agentItems!);
        Assert.Equal(ticket.Id, ownerItems![0].TicketId);
        Assert.Equal(ticket.Id, agentItems![0].TicketId);
        using var outsiderCannotMarkRead = await outsiderClient.PostAsync($"/api/notifications/{ownerItems[0].Id}/read", null, TestCancellation);
        using var ownerMarksRead = await ownerClient.PostAsync($"/api/notifications/{ownerItems[0].Id}/read", null, TestCancellation);
        Assert.Equal(HttpStatusCode.NotFound, outsiderCannotMarkRead.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, ownerMarksRead.StatusCode);

        using var resolve = await agentClient.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/status", new { status = "Resolved" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        Assert.Equal("Resolved", (await resolve.Content.ReadFromJsonAsync<TicketDto>(TestCancellation))?.Status);
        using var readAfterResolution = await ownerClient.GetAsync(messagesPath, TestCancellation);
        using var sendAfterResolution = await ownerClient.PostAsJsonAsync(messagesPath, new { content = "Too late" }, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, readAfterResolution.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, sendAfterResolution.StatusCode);
    }
}
