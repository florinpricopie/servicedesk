using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Chat;
using ServiceDesk.Application.Features.Chat.Send;
using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Domain;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Chat.Send;

public sealed class SendMessageRulesTests
{
    private static readonly TicketConversation Ticket = new(1, 2, TicketStatus.InProgress);
    private static readonly SendMessageCommand Send = new(7, "hello", new(1, UserRole.Client));

    [Theory]
    [InlineData(TicketStatus.Resolved, SendMessageError.Closed)]
    [InlineData(TicketStatus.Cancelled, SendMessageError.Cancelled)]
    public void Closed_states_preserve_history_and_check_membership_before_status_or_text(
        TicketStatus status, SendMessageError expected)
    {
        var closed = Ticket with { Status = status };
        Assert.True(ConversationAccess.CanRead(closed, Send.User));

        var invalid = Send with { Content = "" };
        Assert.Equal(expected, SendMessageRules.Prepare(closed, invalid).Error);
        var outsider = invalid with { User = new(3, UserRole.Client) };
        Assert.Equal(SendMessageError.Forbidden, SendMessageRules.Prepare(closed, outsider).Error);
    }

    [Theory]
    [InlineData(1L, UserRole.Client)]
    [InlineData(2L, UserRole.Agent)]
    public void Prepared_message_keeps_the_ticket_author_and_inner_spaces(long authorId, UserRole role)
    {
        var request = Send with { User = new(authorId, role), Content = "\tPlease  help \n" };
        var result = SendMessageRules.Prepare(Ticket, request);

        Assert.Null(result.Error);
        var message = result.Value;
        Assert.Equal(request.TicketId, message.TicketId);
        Assert.Equal(authorId, message.AuthorId);
        Assert.Equal("Please  help", message.Content);
    }

    [Fact]
    public void Message_length_is_checked_after_trimming()
    {
        var content = new string('x', 2000);
        var result = SendMessageRules.Prepare(Ticket, Send with { Content = " " + content + " " });
        Assert.Equal(content, result.Value.Content);

        foreach (var invalid in new[] { content + "x", "  ", null })
            Assert.Equal(SendMessageError.InvalidMessage,
                SendMessageRules.Prepare(Ticket, Send with { Content = invalid! }).Error);
    }
}
