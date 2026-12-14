using MediatR;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Notifications.Persistence;

namespace ServiceDesk.Application.Features.Notifications.List;

internal sealed class ListNotificationsHandler(INotificationRepository notifications)
    : IRequestHandler<ListNotificationsQuery, IReadOnlyList<NotificationDto>>
{
    public async Task<IReadOnlyList<NotificationDto>> Handle(ListNotificationsQuery request, CancellationToken cancellationToken)
    {
        var items = await notifications.ListByUserAsync(request.User.Id, cancellationToken);
        return items.Select(notification => notification.ToDto()).ToList();
    }
}
