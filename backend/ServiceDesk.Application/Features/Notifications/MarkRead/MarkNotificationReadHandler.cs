using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;

namespace ServiceDesk.Application.Features.Notifications.MarkRead;

public sealed class MarkNotificationReadHandler(INotificationRepository notifications)
    : IRequestHandler<MarkNotificationReadCommand, bool>
{
    public Task<bool> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken) =>
        notifications.MarkReadAsync(request.NotificationId, CurrentUser.Id(request.User), DateTime.UtcNow, cancellationToken);
}
