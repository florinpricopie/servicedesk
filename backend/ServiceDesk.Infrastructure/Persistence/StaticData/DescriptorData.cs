using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.StaticData;

// Fixed catalog data. EF migrations capture changes, alongside their schema.
public static class DescriptorData
{
    public static IReadOnlyList<TicketStatusDescriptor> TicketStatuses { get; }
        = Array.AsReadOnly<TicketStatusDescriptor>([
        new(TicketStatus.Open, "Open", "Open"),
        new(TicketStatus.InProgress, "InProgress", "In progress"),
        new(TicketStatus.Resolved, "Resolved", "Resolved")
    ]);
}
