using Microsoft.IdentityModel.Tokens;

using ServiceDesk.Api.Features.Auth.Login;
using ServiceDesk.Api.Features.Auth.Me;

namespace ServiceDesk.Api.Features.Auth;

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app, SymmetricSecurityKey signingKey)
    {
        app.MapLogin(signingKey);
        app.MapCurrentUser();
    }
}
