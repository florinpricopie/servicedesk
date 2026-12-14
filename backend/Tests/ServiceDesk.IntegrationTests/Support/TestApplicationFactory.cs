using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace ServiceDesk.IntegrationTests.Support;

internal sealed class TestApplicationFactory(
    string connectionString,
    string signingKey = "integration-test-only-signing-key-1234567890",
    Action<IWebHostBuilder>? customize = null) : WebApplicationFactory<Program>
{
    protected override IHost CreateHost(IHostBuilder builder)
    {
        // Minimal hosting reads these settings before ConfigureWebHost. Supply them
        // through this host's startup arguments, never the process environment.
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Jwt:Key"] = signingKey,
            ["SeedDemoData"] = "false"
        }));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Stripe:SecretKey"] = "",
            ["Stripe:WebhookSecret"] = ""
        }));
        customize?.Invoke(builder);
    }
}
