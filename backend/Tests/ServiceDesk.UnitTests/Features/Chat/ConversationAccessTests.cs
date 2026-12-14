using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Chat;
using Xunit;
using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Domain;

namespace ServiceDesk.UnitTests.Features.Chat;

public sealed class ConversationAccessTests
{
    [Fact]
    public void Chat_allows_only_owner_and_assigned_agent_after_assignment()
    {
        var ticket = new TicketConversation(1, 2, TicketStatus.InProgress);
        Assert.True(ConversationAccess.CanRead(ticket, new AuthenticatedUser(1, UserRole.Client)));
        Assert.True(ConversationAccess.CanRead(ticket, new AuthenticatedUser(2, UserRole.Agent)));
        Assert.False(ConversationAccess.CanRead(ticket, new AuthenticatedUser(3, UserRole.Client)));
        Assert.False(ConversationAccess.CanRead(ticket, new AuthenticatedUser(4, UserRole.Agent)));
        Assert.False(ConversationAccess.CanRead(ticket, new AuthenticatedUser(1, UserRole.Agent)));
        Assert.False(ConversationAccess.CanRead(ticket, new AuthenticatedUser(2, UserRole.Client)));
        Assert.False(ConversationAccess.CanRead(new TicketConversation(1, null, TicketStatus.Open), new AuthenticatedUser(1, UserRole.Client)));
    }
}
