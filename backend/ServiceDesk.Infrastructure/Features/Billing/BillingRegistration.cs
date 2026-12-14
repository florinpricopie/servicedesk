using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Features.Billing.Contracts;
using ServiceDesk.Application.Features.Billing.Gateways;
using ServiceDesk.Application.Features.Billing.Persistence;
using Stripe;

namespace ServiceDesk.Infrastructure.Features.Billing;

internal static class BillingRegistration
{
    internal static IServiceCollection AddBilling(this IServiceCollection services)
    {
        services.AddSingleton(provider => StripeBillingSettings.Read(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<IHttpClient>(_ => new SystemNetHttpClient());
        services.AddScoped<ICheckoutGateway, StripeCheckoutGateway>();
        services.AddScoped<ICreditPurchaseRepository, CreditPurchaseRepository>();
        services.AddScoped<ICreditRepository, CreditRepository>();
        services.AddScoped<ICreditDebit>(sp => sp.GetRequiredService<ICreditRepository>());
        return services;
    }
}
