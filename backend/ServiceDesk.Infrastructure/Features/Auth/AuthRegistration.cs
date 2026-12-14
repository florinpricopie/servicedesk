using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ServiceDesk.Application.Features.Auth.Contracts;
using ServiceDesk.Application.Features.Auth.Persistence;
using ServiceDesk.Application.Features.Auth.Security;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Auth;

internal static class AuthRegistration
{
    internal static IServiceCollection AddAuth(this IServiceCollection services)
    {
        services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddScoped<IPasswordVerifier, IdentityPasswordVerifier>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserLookup, UserLookup>();
        return services;
    }
}
