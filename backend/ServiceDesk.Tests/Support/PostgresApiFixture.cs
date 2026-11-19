using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;
using Testcontainers.PostgreSql;
using Xunit;

namespace ServiceDesk.Tests.Support;

// These tests use their own disposable PostgreSQL container, never the Compose database.
public sealed class PostgresApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("servicedesk_regression")
        .WithUsername("servicedesk_test")
        .WithPassword("servicedesk_test_password")
        .Build();

    private WebApplicationFactory<Program>? application;
    public const string Password = "Test-user-password-123!";
    public string ConnectionString => database.GetConnectionString();

    public async Task InitializeAsync()
    {
        try
        {
            await database.StartAsync();
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                "PostgreSQL integration tests require a running Docker daemon and access to postgres:16-alpine. " +
                "They create a disposable container and do not use the application's Compose database.", error);
        }

        application = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Testing");
            host.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = database.GetConnectionString(),
                ["Jwt:Key"] = "integration-test-only-signing-key-1234567890",
                ["SeedDemoData"] = "false",
                ["Stripe:SecretKey"] = "",
                ["Stripe:WebhookSecret"] = ""
            }));
        });

        // Minimal hosting reads these two values before the factory's configuration callback.
        // Restore any pre-existing values immediately after startup; no other tests run in parallel.
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings__Default"] = database.GetConnectionString(),
            ["Jwt__Key"] = "integration-test-only-signing-key-1234567890"
        };
        var original = settings.Keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var (key, value) in settings) Environment.SetEnvironmentVariable(key, value);
            // Start once so EF migrations initialize this disposable database.
            using var client = application.CreateClient();
        }
        finally
        {
            foreach (var (key, value) in original) Environment.SetEnvironmentVariable(key, value);
        }
    }

    public async Task DisposeAsync()
    {
        application?.Dispose();
        await database.DisposeAsync();
    }

    public HttpClient AnonymousClient() => application!.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false
    });

    public async Task<TestUser> CreateUserAsync(string role, int credits = 3)
    {
        using var scope = application!.Services.CreateScope();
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

    public async Task<HttpClient> ClientForAsync(TestUser user)
    {
        var client = AnonymousClient();
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = Password });
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.Token);
        return client;
    }

    public async Task DeleteUserAsync(long id)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FindAsync(id);
        db.Users.Remove(user!);
        await db.SaveChangesAsync();
    }

    public HubConnection HubFor(HttpClient client) => new HubConnectionBuilder()
        .WithUrl("http://localhost/hubs/tickets", options =>
        {
            options.Transports = HttpTransportType.LongPolling;
            options.HttpMessageHandlerFactory = _ => application!.Server.CreateHandler();
            options.AccessTokenProvider = () => Task.FromResult(client.DefaultRequestHeaders.Authorization?.Parameter);
        })
        .Build();

    public async Task<(int Credits, int TicketCount)> UserStateAsync(long userId)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var credits = await db.Users.Where(user => user.Id == userId).Select(user => user.SupportCredits).SingleAsync();
        var ticketCount = await db.Tickets.CountAsync(ticket => ticket.CreatedById == userId);
        return (credits, ticketCount);
    }

    public async Task RejectRollbackTestTicketsAsync(bool reject)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // A test-only constraint forces SaveChanges to fail after the debit has executed.
        var sql = reject
            ? "ALTER TABLE \"Tickets\" ADD CONSTRAINT \"Regression_Reject_Insert\" CHECK (\"Title\" <> 'Force rollback test')"
            : "ALTER TABLE \"Tickets\" DROP CONSTRAINT \"Regression_Reject_Insert\"";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public async Task RejectChatNotificationsAsync(bool reject)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Fail the notification insert inside the disposable database only.
        var sql = reject
            ? "ALTER TABLE \"Notifications\" ADD CONSTRAINT \"Regression_Reject_Chat\" CHECK (\"Message\" <> 'You have a new message on your ticket.') NOT VALID"
            : "ALTER TABLE \"Notifications\" DROP CONSTRAINT \"Regression_Reject_Chat\"";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public async Task RejectTicketLifecycleNotificationsAsync(bool reject)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Existing notifications are retained; only new claim or resolution inserts fail.
        var sql = reject
            ? "ALTER TABLE \"Notifications\" ADD CONSTRAINT \"Regression_Reject_Ticket_Lifecycle\" CHECK (\"Message\" NOT LIKE '% picked up your ticket.' AND \"Message\" <> 'Your ticket has been resolved.') NOT VALID"
            : "ALTER TABLE \"Notifications\" DROP CONSTRAINT \"Regression_Reject_Ticket_Lifecycle\"";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public async Task SetTicketDatesAsync(params long[] ticketIds)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tickets = await db.Tickets.Where(ticket => ticketIds.Contains(ticket.Id)).ToListAsync();
        for (var i = 0; i < ticketIds.Length; i++)
        {
            var ticket = tickets.Single(item => item.Id == ticketIds[i]);
            ticket.CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(i);
        }
        await db.SaveChangesAsync();
    }

    public async Task SetMessageDatesInReverseAsync(long ticketId, params long[] messageIds)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var messages = await db.Messages.Where(message => message.TicketId == ticketId && messageIds.Contains(message.Id)).ToListAsync();
        // Update rows in reverse order so insertion order cannot stand in for the ID tie-breaker.
        foreach (var id in messageIds.Reverse())
        {
            messages.Single(message => message.Id == id).CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            await db.SaveChangesAsync();
        }
    }

    public async Task<long[]> AddNotificationsAsync(long userId, long ticketId, int count, DateTime firstCreatedAt)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var items = Enumerable.Range(0, count).Select(index => new Notification
        {
            UserId = userId, TicketId = ticketId, Message = $"Notification {index}", CreatedAt = firstCreatedAt.AddMinutes(index)
        }).ToArray();
        db.Notifications.AddRange(items);
        await db.SaveChangesAsync();
        return items.Select(item => item.Id).ToArray();
    }

    public async Task<(long? AssignedToId, string Status, int NotificationCount)> AssignmentStateAsync(long ticketId)
    {
        using var scope = application!.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ticket = await db.Tickets.AsNoTracking().SingleAsync(ticket => ticket.Id == ticketId);
        var notificationCount = await db.Notifications.CountAsync(notification => notification.TicketId == ticketId);
        return (ticket.AssignedToId, TicketStatuses.Code(ticket.StatusId), notificationCount);
    }

    public sealed record TestUser(long Id, string Email);
    private sealed record LoginResponse(string Token);
}
