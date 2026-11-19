using System.Security.Claims;
using MediatR;

namespace ServiceDesk.Application.Features.Notifications.MarkRead;

public sealed record MarkNotificationReadCommand(long NotificationId, ClaimsPrincipal User) : IRequest<bool>;
