namespace ServiceDesk.Domain;

public sealed class TicketMessage
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public long AuthorId { get; set; }
    public AppUser Author { get; set; } = null!;
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
