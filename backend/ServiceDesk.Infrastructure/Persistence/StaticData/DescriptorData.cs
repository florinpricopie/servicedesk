using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.StaticData;

// Fixed catalog data. EF migrations capture changes, alongside their schema.
internal static class DescriptorData
{
    public static IReadOnlyList<TicketStatusDescriptor> TicketStatuses { get; }
        = Array.AsReadOnly<TicketStatusDescriptor>([
        new(TicketStatus.Open, "Open", "Open"),
        new(TicketStatus.InProgress, "InProgress", "In progress"),
        new(TicketStatus.Resolved, "Resolved", "Resolved"),
        new(TicketStatus.Cancelled, "Cancelled", "Cancelled")
    ]);
}
