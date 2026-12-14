using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.Api.Features.Tickets.Resolve;

public sealed record UpdateStatusRequest(string? Status = null, int? StatusId = null)
{
    public TicketStatus? ToStatus()
    {
        var legacy = TicketStatuses.Parse(Status);
        if (StatusId is null) return legacy;
        if (!Enum.IsDefined(typeof(TicketStatus), StatusId.Value)) return null;
        var status = (TicketStatus)StatusId.Value;
        return Status is null || legacy == status ? status : null;
    }
}
