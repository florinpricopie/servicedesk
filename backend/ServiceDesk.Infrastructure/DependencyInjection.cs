using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Abstractions.Security;
using ServiceDesk.Application.Features.Chat;
using ServiceDesk.Application.Features.Tickets;
using ServiceDesk.Infrastructure.Auth;
using ServiceDesk.Infrastructure.Chat;
using ServiceDesk.Infrastructure.Notifications;
using ServiceDesk.Infrastructure.Tickets;
using ServiceDesk.Infrastructure.Users;

namespace ServiceDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IPasswordVerifier, IdentityPasswordVerifier>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<ITicketQueries, TicketQueries>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IMessageRepository, MessageRepository>();
        services.AddScoped<IChatQueries, ChatQueries>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        return services;
    }
}
