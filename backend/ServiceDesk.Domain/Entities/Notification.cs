namespace ServiceDesk.Domain;

public sealed class Notification
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public long TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public required string Message { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}
