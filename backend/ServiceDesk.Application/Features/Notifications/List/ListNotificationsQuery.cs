using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Notifications.Models;

namespace ServiceDesk.Application.Features.Notifications.List;

public sealed record ListNotificationsQuery(ClaimsPrincipal User) : IRequest<IReadOnlyList<NotificationDto>>;
