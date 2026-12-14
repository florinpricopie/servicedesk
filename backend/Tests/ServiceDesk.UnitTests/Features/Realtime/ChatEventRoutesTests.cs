using ServiceDesk.Api.Realtime;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Chat.Send;
using ServiceDesk.Application.Features.Notifications.Contracts;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Realtime;

public sealed class ChatEventRoutesTests
{
    [Theory]
    [InlineData(11, 22)]
    [InlineData(22, 11)]
    public void Message_goes_to_ticket_and_notice_only_to_recipient(long author, long target)
    {
        var message = new MessageDto(42, 7, author, "Name", "Message", DateTime.UnixEpoch);
        var notice = new NotificationDto(43, 7, "New message", DateTime.UnixEpoch, null);
        var deliveries = ChatEventRoutes.Sent(new MessageChange(message, notice, target));

        Assert.Equal(new RealtimeDelivery[]
        {
            new("ticket:7", "MessageCreated", message),
            new($"user:{target}", "NotificationCreated", notice)
        }, deliveries);
    }
}
