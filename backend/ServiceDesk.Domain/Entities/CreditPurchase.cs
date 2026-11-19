namespace ServiceDesk.Domain;

public sealed class CreditPurchase
{
    public long Id { get; set; }
    public required string SessionId { get; set; }
    public long UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public long AmountMinor { get; set; }
    public required string Currency { get; set; }
    public int Credits { get; set; }
    public DateTime? CompletedAt { get; set; }
}
