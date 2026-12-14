using MediatR;
using ServiceDesk.Application.Features.Notifications.Persistence;

namespace ServiceDesk.Application.Features.Notifications.MarkRead;

internal sealed class MarkNotificationReadHandler(INotificationRepository notifications)
    : IRequestHandler<MarkNotificationReadCommand, bool>
{
    public Task<bool> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken) =>
        notifications.MarkReadAsync(request.NotificationId, request.User.Id, DateTime.UtcNow, cancellationToken);
}
