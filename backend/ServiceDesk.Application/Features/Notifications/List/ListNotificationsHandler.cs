using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Notifications.Models;

namespace ServiceDesk.Application.Features.Notifications.List;

public sealed class ListNotificationsHandler(INotificationRepository notifications)
    : IRequestHandler<ListNotificationsQuery, IReadOnlyList<NotificationDto>>
{
    public async Task<IReadOnlyList<NotificationDto>> Handle(ListNotificationsQuery request, CancellationToken cancellationToken)
    {
        var items = await notifications.ListByUserAsync(CurrentUser.Id(request.User), cancellationToken);
        return items.Select(notification => notification.ToDto()).ToList();
    }
}
