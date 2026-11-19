namespace ServiceDesk.Domain;

public sealed class AppUser
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public required string Role { get; set; }
    public int SupportCredits { get; set; } = 3;
}
