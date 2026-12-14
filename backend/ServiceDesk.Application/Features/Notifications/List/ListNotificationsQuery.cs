using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Features.Notifications.Contracts;

namespace ServiceDesk.Application.Features.Notifications.List;

public sealed record ListNotificationsQuery(AuthenticatedUser User) : IRequest<IReadOnlyList<NotificationDto>>;
