using System.Security.Claims;
using ServiceDesk.Application.Features.Chat;
using Xunit;
using static ServiceDesk.Tests.Support.DomainTestData;

namespace ServiceDesk.Tests.Features.Chat;

public sealed class ConversationAccessTests
{
    [Fact]
    public void Chat_allows_only_owner_and_assigned_agent_after_assignment()
    {
        var ticket = Ticket(owner: 1, assignee: 2);
        Assert.True(ConversationAccess.CanChat(ticket, User(1, "Client")));
        Assert.True(ConversationAccess.CanChat(ticket, User(2, "Agent")));
        Assert.False(ConversationAccess.CanChat(ticket, User(3, "Client")));
        Assert.False(ConversationAccess.CanChat(ticket, User(4, "Agent")));
        Assert.False(ConversationAccess.CanChat(Ticket(1, null, "Open"), User(1, "Client")));
    }

    private static ClaimsPrincipal User(long id, string role) => new(new ClaimsIdentity([
        new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)
    ], "test"));
}
