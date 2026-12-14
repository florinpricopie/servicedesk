using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Infrastructure.Features.Auth;
using ServiceDesk.Infrastructure.Features.Billing;
using ServiceDesk.Infrastructure.Features.Chat;
using ServiceDesk.Infrastructure.Features.Notifications;
using ServiceDesk.Infrastructure.Features.Tickets;

namespace ServiceDesk.Infrastructure;

public static class DependencyInjection
{
    public static void ValidateInfrastructureSettings(this IServiceProvider services) =>
        _ = services.GetRequiredService<StripeBillingSettings>();

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddAuth();
        services.AddBilling();
        services.AddChat();
        services.AddNotifications();
        services.AddTickets();
        return services;
    }
}
