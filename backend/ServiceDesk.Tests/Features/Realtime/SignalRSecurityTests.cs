using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using ServiceDesk.Tests.Support;
using Xunit;

namespace ServiceDesk.Tests.Features.Realtime;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class SignalRSecurityTests(PostgresApiFixture fixture)
{
    private const string TestSigningKey = "signalr-security-test-only-key-1234567890";

    [Fact]
    public async Task WebSocket_connection_closes_when_its_token_expires()
    {
        var user = await fixture.CreateUserAsync("Client");
        using var logs = new CapturedLogs();
        using var application = StartApplication(logs);
        var token = CreateToken(user.Id, DateTime.UtcNow.AddSeconds(7));
        var webSocketClient = application.Server.CreateWebSocketClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var socket = await webSocketClient.ConnectAsync(
            new Uri($"ws://localhost/hubs/tickets?access_token={Uri.EscapeDataString(token)}"), timeout.Token);

        // Complete the actual SignalR protocol handshake before waiting for expiry.
        var handshake = Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e");
        await socket.SendAsync(handshake, WebSocketMessageType.Text, true, timeout.Token);
        var buffer = new byte[4096];
        var firstFrame = await socket.ReceiveAsync(buffer, timeout.Token);
        Assert.Equal(WebSocketMessageType.Text, firstFrame.MessageType);
        Assert.StartsWith("{}\u001e", Encoding.UTF8.GetString(buffer, 0, firstFrame.Count));

        WebSocketReceiveResult frame;
        do
        {
            frame = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
        } while (frame.MessageType != WebSocketMessageType.Close);
        Assert.Equal(WebSocketState.CloseReceived, socket.State);
        Assert.False(logs.Messages.Any(message => message.Contains(token, StringComparison.Ordinal)),
            "An authenticated synthetic access token appeared in application logs.");
    }

    [Fact]
    public async Task Hub_query_token_is_not_in_server_logs()
    {
        using var logs = new CapturedLogs();
        using var application = StartApplication(logs);
        using var client = application.CreateClient();
        var syntheticToken = $"fake-token-{Guid.NewGuid():N}";
        using var response = await client.GetAsync($"/hubs/tickets?access_token={Uri.EscapeDataString(syntheticToken)}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        // A control entry proves the provider is active. Do not print the token on failure.
        application.Services.GetRequiredService<ILogger<SignalRSecurityTests>>().LogInformation("SignalR logging test control");
        Assert.Contains(logs.Messages, message => message.Contains("SignalR logging test control", StringComparison.Ordinal));
        Assert.False(logs.Messages.Any(message => message.Contains(syntheticToken, StringComparison.Ordinal)),
            "A synthetic access token appeared in application logs.");
    }

    [Fact]
    public async Task Expired_token_in_clock_skew_is_rejected_by_hub_but_http_remains_unchanged()
    {
        var user = await fixture.CreateUserAsync("Client");
        using var logs = new CapturedLogs();
        using var application = StartApplication(logs);
        var token = CreateToken(user.Id, DateTime.UtcNow.AddSeconds(-5));
        using var httpClient = application.CreateClient();
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var me = await httpClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var hubClient = application.CreateClient();
        using var negotiation = await hubClient.PostAsync(
            $"/hubs/tickets/negotiate?negotiateVersion=1&access_token={Uri.EscapeDataString(token)}", null);
        Assert.Equal(HttpStatusCode.Unauthorized, negotiation.StatusCode);
    }

    private WebApplicationFactory<Program> StartApplication(ILoggerProvider? logProvider = null)
    {
        var application = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Testing");
            host.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = fixture.ConnectionString,
                ["Jwt:Key"] = TestSigningKey,
                ["SeedDemoData"] = "false",
                ["Logging:LogLevel:Default"] = "Warning",
                ["Logging:Console:LogLevel:Default"] = "Information",
                ["Stripe:SecretKey"] = "",
                ["Stripe:WebhookSecret"] = ""
            }));
            if (logProvider is not null)
            {
                host.ConfigureLogging(logging =>
                {
                    logging.ClearProviders();
                    logging.AddProvider(logProvider);
                    logging.SetMinimumLevel(LogLevel.Warning);
                });
            }
        });

        // Minimal hosting reads these settings during startup, before the factory callback.
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings__Default"] = fixture.ConnectionString,
            ["Jwt__Key"] = TestSigningKey
        };
        var original = settings.Keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var (key, value) in settings) Environment.SetEnvironmentVariable(key, value);
            using var client = application.CreateClient();
            return application;
        }
        catch
        {
            application.Dispose();
            throw;
        }
        finally
        {
            foreach (var (key, value) in original) Environment.SetEnvironmentVariable(key, value);
        }
    }

    private static string CreateToken(long userId, DateTime expires) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "ServiceDesk", "ServiceDesk.Client",
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Role, "Client")],
            expires: expires,
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey)), SecurityAlgorithms.HmacSha256)));

    [ProviderAlias("Console")]
    private sealed class CapturedLogs : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> messages = new();
        public IEnumerable<string> Messages => messages;
        public ILogger CreateLogger(string categoryName) => new CapturedLogger(messages);
        public void Dispose() { }

        private sealed class CapturedLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                messages.Enqueue(formatter(state, exception) + (exception is null ? "" : Environment.NewLine + exception));
        }
    }
}
