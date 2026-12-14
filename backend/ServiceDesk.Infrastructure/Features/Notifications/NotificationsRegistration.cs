using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Notifications.Persistence;

namespace ServiceDesk.Infrastructure.Features.Notifications;

internal static class NotificationsRegistration
{
    internal static IServiceCollection AddNotifications(this IServiceCollection services)
    {
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationWriter>(sp => sp.GetRequiredService<INotificationRepository>());
        return services;
    }
}
