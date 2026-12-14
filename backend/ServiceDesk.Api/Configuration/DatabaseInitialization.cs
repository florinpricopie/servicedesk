using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Api.Development;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;

namespace ServiceDesk.Api.Configuration;

internal static class DatabaseInitialization
{
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("SeedDemoData"))
            await DemoData.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>());
    }
}
