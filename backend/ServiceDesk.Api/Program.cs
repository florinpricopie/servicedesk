using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ServiceDesk;
using ServiceDesk.Application.Features.Tickets.Create;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.Billing;

var builder = WebApplication.CreateBuilder(args);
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
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Default to a PostgreSQL connection string.");
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Set Jwt__Key to a secret of at least 32 UTF-8 bytes.");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"];

builder.Services.AddInfrastructure(connection);
builder.Services.AddBilling();
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<CreateTicketCommand>());
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = "ServiceDesk",
        ValidateAudience = true, ValidAudience = "ServiceDesk.Client",
        ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30)
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.Request.Path.StartsWithSegments("/hubs/tickets") && !string.IsNullOrEmpty(context.Request.Query["access_token"]))
                context.Token = context.Request.Query["access_token"];
            return Task.CompletedTask;
        },
        OnTokenValidated = context =>
        {
            // HTTP retains its existing clock skew, but an expired token must not
            // establish a new SignalR connection during that grace period.
            if (context.HttpContext.Request.Path.StartsWithSegments("/hubs/tickets") &&
                context.SecurityToken.ValidTo <= DateTime.UtcNow)
                context.Fail("Expired tokens cannot establish SignalR connections.");
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();
// Resolve and validate configuration before serving requests, including test-key enforcement.
_ = app.Services.GetRequiredService<StripeBillingSettings>();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("SeedDemoData"))
        await DemoData.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>());
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapAuthEndpoints(signingKey);

app.MapDescriptorEndpoints();
app.MapTicketEndpoints();
app.MapChatEndpoints();
app.MapNotificationEndpoints();
app.MapBillingEndpoints();
app.MapHub<TicketHub>("/hubs/tickets", options => options.CloseOnAuthenticationExpiration = true).RequireAuthorization();
app.Run();

public partial class Program;
