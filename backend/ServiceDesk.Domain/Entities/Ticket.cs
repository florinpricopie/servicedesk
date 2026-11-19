namespace ServiceDesk.Domain;

public sealed class Ticket
{
    public long Id { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string Category { get; set; }
    public required string Priority { get; set; }
    public TicketStatus StatusId { get; set; } = TicketStatus.Open;
    public TicketStatusDescriptor StatusDescriptor { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedById { get; set; }
    public AppUser CreatedBy { get; set; } = null!;
    public long? AssignedToId { get; set; }
    public AppUser? AssignedTo { get; set; }
}
