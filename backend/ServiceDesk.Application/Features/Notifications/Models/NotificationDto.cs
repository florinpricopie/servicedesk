namespace ServiceDesk.Application.Features.Notifications.Models;

public sealed record NotificationDto(long Id, long TicketId, string Message, DateTime CreatedAt, DateTime? ReadAt);
