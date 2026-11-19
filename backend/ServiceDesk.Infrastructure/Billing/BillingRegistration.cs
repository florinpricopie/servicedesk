using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Abstractions.Billing;
using ServiceDesk.Application.Abstractions.Persistence;
using Stripe;

namespace ServiceDesk.Infrastructure.Billing;

public static class BillingRegistration
{
    public static IServiceCollection AddBilling(this IServiceCollection services)
    {
        services.AddSingleton(provider => StripeBillingSettings.Read(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<IHttpClient>(_ => new SystemNetHttpClient());
        services.AddScoped<ICheckoutGateway, StripeCheckoutGateway>();
        services.AddScoped<ICreditPurchaseRepository, CreditPurchaseRepository>();
        return services;
    }
}
