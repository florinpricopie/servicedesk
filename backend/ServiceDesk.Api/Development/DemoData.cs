using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;

namespace ServiceDesk.Api.Development;

internal static class DemoData
{
    public static async Task SeedAsync(AppDbContext db, IPasswordHasher<AppUser> hasher)
    {
        if (await db.Users.AnyAsync()) return;
        var client = new AppUser { Name = "Alex Morgan", Email = "client@example.com", Role = "Client", PasswordHash = "" };
        client.PasswordHash = hasher.HashPassword(client, "Client123!");
        var agent = new AppUser { Name = "Taylor Reed", Email = "agent@example.com", Role = "Agent", PasswordHash = "" };
        agent.PasswordHash = hasher.HashPassword(agent, "Agent123!");
        db.Users.AddRange(client, agent);
        db.Tickets.AddRange(
            new Ticket { Title = "Cannot access my account", Description = "I need help signing in to my account.", Category = "Account", Priority = "High", CreatedBy = client, CreatedAt = DateTime.UtcNow.AddHours(-4) },
            new Ticket { Title = "Question about an invoice", Description = "Could you clarify the line items on my latest invoice?", Category = "Billing", Priority = "Medium", CreatedBy = client, AssignedTo = agent, StatusId = TicketStatus.InProgress, CreatedAt = DateTime.UtcNow.AddDays(-1) }
        );
        await db.SaveChangesAsync();
    }
}
