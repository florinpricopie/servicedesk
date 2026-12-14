using ServiceDesk.Application.Common.Identity;
using MediatR;

namespace ServiceDesk.Application.Features.Notifications.MarkRead;

public sealed record MarkNotificationReadCommand(long NotificationId, AuthenticatedUser User) : IRequest<bool>;
