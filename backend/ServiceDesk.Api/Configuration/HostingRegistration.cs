using ServiceDesk.Api.Realtime;

namespace ServiceDesk.Api.Configuration;

internal static class HostingRegistration
{
    public static void AddApiHosting(this WebApplicationBuilder builder)
    {
        // Hosting Diagnostics logs URLs before middleware can redact SignalR query tokens.
        // Provider-specific rules take precedence, so apply the category restriction to
        // each configured provider after all logging configuration has been loaded.
        builder.Services.PostConfigure<LoggerFilterOptions>(options =>
        {
            const string hostingDiagnostics = "Microsoft.AspNetCore.Hosting.Diagnostics";
            var providers = options.Rules.Select(rule => rule.ProviderName)
                .Where(provider => provider is not null).Distinct(StringComparer.Ordinal).ToArray();
            options.Rules.Add(new LoggerFilterRule(null, hostingDiagnostics, LogLevel.Warning, null));
            foreach (var provider in providers)
                options.Rules.Add(new LoggerFilterRule(provider, hostingDiagnostics, LogLevel.Warning, null));
        });

        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"];
        builder.Services.AddSignalR();
        builder.Services.AddScoped<RealtimePublisher>();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
    }
}
