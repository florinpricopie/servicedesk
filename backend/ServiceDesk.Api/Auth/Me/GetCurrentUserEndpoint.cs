using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Auth.Me;

namespace ServiceDesk;

internal static class GetCurrentUserEndpoint
{
    public static void MapCurrentUser(this WebApplication app) =>
        app.MapGet("/api/auth/me", async (ClaimsPrincipal principal, ISender sender) =>
        {
            var user = await sender.Send(new GetCurrentUserQuery(CurrentUser.Id(principal)));
            return user is null ? Results.Unauthorized() : Results.Ok(user);
        }).RequireAuthorization();
}
