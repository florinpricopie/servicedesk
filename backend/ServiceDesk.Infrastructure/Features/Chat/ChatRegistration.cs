using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Features.Chat.Persistence;

namespace ServiceDesk.Infrastructure.Features.Chat;

internal static class ChatRegistration
{
    internal static IServiceCollection AddChat(this IServiceCollection services)
    {
        services.AddScoped<IMessageRepository, MessageRepository>();
        services.AddScoped<IChatQueries, ChatQueries>();
        return services;
    }
}
