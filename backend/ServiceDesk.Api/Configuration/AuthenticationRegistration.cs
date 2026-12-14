using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using ServiceDesk.Api.Identity;
using ServiceDesk.Api.Realtime;

namespace ServiceDesk.Api.Configuration;

internal static class AuthenticationRegistration
{
    public static SymmetricSecurityKey AddApiAuthentication(this WebApplicationBuilder builder)
    {
        var jwtKey = builder.Configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
            throw new InvalidOperationException("Set Jwt__Key to a secret of at least 32 UTF-8 bytes.");
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = "ServiceDesk",
                ValidateAudience = true, ValidAudience = "ServiceDesk.Client",
                ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey,
                ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30)
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    if (context.Request.Path.StartsWithSegments(TicketHub.Route) && !string.IsNullOrEmpty(context.Request.Query["access_token"]))
                        context.Token = context.Request.Query["access_token"];
                    return Task.CompletedTask;
                },
                OnTokenValidated = context =>
                {
                    if (context.Principal?.ReadIdentity() is null)
                        context.Fail("Invalid user ID or role.");

                    // HTTP retains its existing clock skew, but an expired token must not
                    // establish a new SignalR connection during that grace period.
                    if (context.HttpContext.Request.Path.StartsWithSegments(TicketHub.Route) &&
                        context.SecurityToken.ValidTo <= DateTime.UtcNow)
                        context.Fail("Expired tokens cannot establish SignalR connections.");
                    return Task.CompletedTask;
                }
            };
        });
        builder.Services.AddAuthorization();
        return signingKey;
    }
}
