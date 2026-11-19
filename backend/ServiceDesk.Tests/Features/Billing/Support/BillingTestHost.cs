using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;
using ServiceDesk.Tests.Support;
using Stripe;

namespace ServiceDesk.Tests.Features.Billing.Support;

// Real API, Stripe serialization/signature verification and PostgreSQL; only outbound HTTP is replaced.
internal sealed class BillingTestHost : IDisposable
{
    public const string WebhookSecret = "whsec_billing_regression_only";
    private readonly WebApplicationFactory<Program> application;
    private readonly HttpClient providerClient;
    private readonly PostgresApiFixture fixture;
    public string SessionId { get; } = "cs_test_" + Guid.NewGuid().ToString("N");
    public string? CheckoutBody { get; private set; }
    public int ProviderCalls { get; private set; }
    public HttpClient Client { get; }

    public BillingTestHost(PostgresApiFixture fixture, bool enabled = true, bool providerFails = false)
    {
        this.fixture = fixture;
        providerClient = new HttpClient(new StripeTransport(this, providerFails));
        application = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Testing");
            host.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = fixture.ConnectionString,
                ["Jwt:Key"] = "integration-test-only-signing-key-1234567890",
                ["SeedDemoData"] = "false",
                ["Stripe:SecretKey"] = enabled ? "sk_test_billing_regression_only" : "",
                ["Stripe:WebhookSecret"] = enabled ? WebhookSecret : "",
                ["Stripe:SuccessUrl"] = "http://localhost:5173/?checkout=success",
                ["Stripe:CancelUrl"] = "http://localhost:5173/?checkout=cancelled",
                ["Stripe:AmountMinor"] = "2500", ["Stripe:Currency"] = "ron", ["Stripe:CreditsPerPurchase"] = "5"
            }));
            host.ConfigureServices(services =>
            {
                services.RemoveAll<Stripe.IHttpClient>();
                services.AddSingleton<Stripe.IHttpClient>(new SystemNetHttpClient(providerClient, maxNetworkRetries: 0, enableTelemetry: false));
            });
        });
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings__Default"] = fixture.ConnectionString,
            ["Jwt__Key"] = "integration-test-only-signing-key-1234567890"
        };
        var original = settings.Keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var (key, value) in settings) Environment.SetEnvironmentVariable(key, value);
            Client = application.CreateClient();
        }
        finally { foreach (var (key, value) in original) Environment.SetEnvironmentVariable(key, value); }
    }

    public AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.ConnectionString).Options);

    public async Task<HttpClient> ClientFor(PostgresApiFixture.TestUser user)
    {
        using var login = await Client.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = PostgresApiFixture.Password });
        login.EnsureSuccessStatusCode();
        var session = await login.Content.ReadFromJsonAsync<JsonElement>();
        var client = application.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("token").GetString());
        return client;
    }

    public async Task SeedPurchase(long userId, long amount = 2500, string currency = "ron", int credits = 5)
    {
        await using var db = Db();
        db.CreditPurchases.Add(new CreditPurchase { UserId = userId, SessionId = SessionId, AmountMinor = amount, Currency = currency, Credits = credits });
        await db.SaveChangesAsync();
    }

    public string Payload(long userId, long amount = 2500, string currency = "ron", string type = "checkout.session.completed", string paymentStatus = "paid", string mode = "payment", bool live = false, string objectType = "checkout.session") =>
        JsonSerializer.Serialize(new
        {
            id = "evt_" + Guid.NewGuid().ToString("N"), @object = "event", api_version = StripeConfiguration.ApiVersion,
            type, livemode = live, request = (object?)null, data = new { @object = new
            {
                id = SessionId, @object = objectType, amount_total = amount, currency,
                client_reference_id = userId.ToString(), payment_status = paymentStatus, mode
            } }
        });

    public Task<HttpResponseMessage> Send(string payload, string? secret = WebhookSecret, long? timestamp = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/billing/webhook") { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        if (secret is not null)
        {
            var time = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{payload}"));
            request.Headers.Add("Stripe-Signature", $"t={time},v1={Convert.ToHexString(hash).ToLowerInvariant()}");
        }
        return SendAndDispose(request);
    }

    private async Task<HttpResponseMessage> SendAndDispose(HttpRequestMessage request)
    {
        using (request) return await Client.SendAsync(request);
    }

    public void Dispose() { Client.Dispose(); application.Dispose(); providerClient.Dispose(); }

    private sealed class StripeTransport(BillingTestHost host, bool fails) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method != HttpMethod.Post || request.RequestUri?.AbsolutePath != "/v1/checkout/sessions")
                throw new InvalidOperationException("Unexpected outbound Stripe request.");
            host.ProviderCalls++;
            host.CheckoutBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(fails ? HttpStatusCode.BadRequest : HttpStatusCode.OK)
            {
                Content = new StringContent(fails ? "{\"error\":{\"type\":\"invalid_request_error\",\"message\":\"Simulated provider failure\"}}" :
                    JsonSerializer.Serialize(new { id = host.SessionId, @object = "checkout.session", url = "https://checkout.stripe.com/test-session" }), Encoding.UTF8, "application/json")
            };
        }
    }
}
