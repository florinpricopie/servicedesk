using Microsoft.IdentityModel.Tokens;

namespace ServiceDesk;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app, SymmetricSecurityKey signingKey)
    {
        app.MapLogin(signingKey);
        app.MapCurrentUser();
    }
}
