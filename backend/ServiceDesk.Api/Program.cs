using ServiceDesk.Api.Configuration;
using ServiceDesk.Api.Features.Auth;
using ServiceDesk.Api.Features.Billing;
using ServiceDesk.Api.Features.Chat;
using ServiceDesk.Api.Features.Descriptors;
using ServiceDesk.Api.Features.Notifications;
using ServiceDesk.Api.Features.Tickets;
using ServiceDesk.Api.Realtime;
using ServiceDesk.Application;
using ServiceDesk.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddApiHosting();
var signingKey = builder.AddApiAuthentication();
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Default to a PostgreSQL connection string.");
builder.Services.AddInfrastructure(connection);
builder.Services.AddMediatR(config => config.RegisterServicesFromAssembly(typeof(ApplicationAssembly).Assembly));

var app = builder.Build();
// Resolve and validate configuration before serving requests, including test-key enforcement.
app.Services.ValidateInfrastructureSettings();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
await app.InitializeDatabaseAsync();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapAuthEndpoints(signingKey);
app.MapDescriptorEndpoints();
app.MapTicketEndpoints();
app.MapChatEndpoints();
app.MapNotificationEndpoints();
app.MapBillingEndpoints();
app.MapHub<TicketHub>(TicketHub.Route, options => options.CloseOnAuthenticationExpiration = true).RequireAuthorization();
app.Run();

public partial class Program;
