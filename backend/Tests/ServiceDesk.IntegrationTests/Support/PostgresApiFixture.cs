using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;
using Xunit;

namespace ServiceDesk.IntegrationTests.Support;

public sealed class PostgresApiFixture(PostgresDatabase database) : IAsyncLifetime
{
    private readonly TestSchema schema = new(database);
    private bool disposed;
    private TestApplicationFactory application = null!;
    public const string Password = "Test-user-password-123!";
    public string ConnectionString => schema.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await schema.CreateAsync();
        try
        {
            application = new TestApplicationFactory(ConnectionString);
            using var client = application.CreateClient();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true;
        try
        {
            if (application is not null) await application.DisposeAsync();
        }
        finally
        {
            await schema.DisposeAsync();
        }
    }

    internal AppDbContext OpenDatabase() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);

    public HttpClient AnonymousClient() => application.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false
    });

    public async Task<TestUser> CreateUserAsync(string role, int credits = 3)
    {
        using var scope = application.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new AppUser
        {
            Name = $"Test {role}",
            Email = $"{Guid.NewGuid():N}@example.invalid",
            PasswordHash = "",
            Role = role,
            SupportCredits = credits
        };
        user.PasswordHash = new PasswordHasher<AppUser>().HashPassword(user, Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return new TestUser(user.Id, user.Email);
    }

    public Task<HttpClient> ClientForAsync(TestUser user) => application.ClientForAsync(user);

    public async Task DeleteUserAsync(long id)
    {
        using var scope = application.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FindAsync(id);
        db.Users.Remove(user!);
        await db.SaveChangesAsync();
    }

    public HubConnection HubFor(HttpClient client) => new HubConnectionBuilder()
        .WithUrl("http://localhost/hubs/tickets", options =>
        {
            options.Transports = HttpTransportType.LongPolling;
            options.HttpMessageHandlerFactory = _ => application.Server.CreateHandler();
            options.AccessTokenProvider = () => Task.FromResult(client.DefaultRequestHeaders.Authorization?.Parameter);
        })
        .Build();

    public async Task<(int Credits, int TicketCount)> UserStateAsync(long userId)
    {
        using var scope = application.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var credits = await db.Users.Where(user => user.Id == userId).Select(user => user.SupportCredits).SingleAsync();
        var ticketCount = await db.Tickets.CountAsync(ticket => ticket.CreatedById == userId);
        return (credits, ticketCount);
    }

    public sealed record TestUser(long Id, string Email);
}
