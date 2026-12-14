using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application;
using ServiceDesk.Application.Features.Auth.Security;
using ServiceDesk.Application.Features.Billing.Contracts;
using ServiceDesk.Application.Features.Billing.Persistence;
using ServiceDesk.Application.Features.Chat.Persistence;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Notifications.Persistence;
using ServiceDesk.Application.Features.Tickets.Contracts;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Infrastructure;
using Xunit;

namespace ServiceDesk.ArchitectureTests;

public sealed class ContractRegistrationTests
{
    [Fact]
    public void Every_request_resolves_one_internal_handler_without_connecting_to_Postgres()
    {
        var application = typeof(ApplicationAssembly).Assembly;
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddInfrastructure("Host=localhost;Database=registration_only")
            .AddMediatR(config => config.RegisterServicesFromAssembly(application))
            .BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var requests = application.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(IBaseRequest).IsAssignableFrom(type));
        Assert.NotEmpty(requests);
        foreach (var request in requests)
        {
            Assert.True(request.IsVisible, request.FullName);
            var contract = request.GetInterfaces().SingleOrDefault(type =>
                type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IRequest<>));
            var handler = contract is null
                ? typeof(IRequestHandler<>).MakeGenericType(request)
                : typeof(IRequestHandler<,>).MakeGenericType(request, contract.GenericTypeArguments[0]);
            var implementation = Assert.Single(scope.ServiceProvider.GetServices(handler));
            Assert.NotNull(implementation);
            Assert.False(implementation.GetType().IsVisible, handler.FullName);
        }
    }

    [Fact]
    public void Cross_feature_writes_share_the_scoped_repositories()
    {
        using var provider = new ServiceCollection()
            .AddInfrastructure("Host=localhost;Database=registration_only")
            .BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;

        Assert.NotNull(services.GetRequiredService<IPasswordVerifier>());
        Assert.NotNull(services.GetRequiredService<IChatQueries>());
        Assert.Same(services.GetRequiredService<ICreditRepository>(), services.GetRequiredService<ICreditDebit>());
        Assert.Same(services.GetRequiredService<ITicketRepository>(), services.GetRequiredService<ITicketConversations>());
        Assert.Same(services.GetRequiredService<INotificationRepository>(), services.GetRequiredService<INotificationWriter>());

        using var other = provider.CreateScope();
        Assert.NotSame(services.GetRequiredService<AppDbContext>(), other.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    [Fact]
    public void Coordinated_inserts_are_staged_in_the_same_context()
    {
        using var provider = new ServiceCollection()
            .AddInfrastructure("Host=localhost;Database=registration_only")
            .BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AppDbContext>();
        var message = new ServiceDesk.Domain.TicketMessage { TicketId = 7, AuthorId = 1, Content = "Hello" };

        services.GetRequiredService<IMessageRepository>().Insert(message);
        var notice = services.GetRequiredService<INotificationWriter>().Create(2, 7, "New message");

        Assert.Contains(message, db.Messages.Local);
        Assert.Contains(notice, db.Notifications.Local);
    }
}
