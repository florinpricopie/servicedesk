using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Application.Features.Tickets.Persistence;

namespace ServiceDesk.Infrastructure.Features.Tickets;

internal static class TicketsRegistration
{
    internal static IServiceCollection AddTickets(this IServiceCollection services)
    {
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<ITicketConversations>(sp => sp.GetRequiredService<ITicketRepository>());
        services.AddScoped<ITicketQueries, TicketQueries>();
        return services;
    }
}
