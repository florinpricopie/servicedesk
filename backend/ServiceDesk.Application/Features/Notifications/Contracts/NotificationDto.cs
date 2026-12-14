namespace ServiceDesk.Application.Features.Notifications.Contracts;

public sealed record NotificationDto(long Id, long TicketId, string Message, DateTime CreatedAt, DateTime? ReadAt);
