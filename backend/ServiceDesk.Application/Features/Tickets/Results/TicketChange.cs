using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.Application.Features.Tickets.Results;

public sealed record TicketChange(TicketDto Ticket, NotificationDto Notification);
