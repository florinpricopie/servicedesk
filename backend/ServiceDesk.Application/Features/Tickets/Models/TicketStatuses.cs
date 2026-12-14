using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Models;

public static class TicketStatuses
{
    public static string Code(TicketStatus status) => Enum.IsDefined(status)
        ? status.ToString() : throw new ArgumentOutOfRangeException(nameof(status));

    public static TicketStatus? Parse(string? code) =>
        Enum.TryParse<TicketStatus>(code, out var status) && Enum.IsDefined(status) && status.ToString() == code
            ? status : null;
}
