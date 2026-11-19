using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Notifications.Models;

namespace ServiceDesk.Application.Features.Chat.Send;

public sealed record MessageChange(MessageDto Message, NotificationDto Notification, long TargetUserId);
