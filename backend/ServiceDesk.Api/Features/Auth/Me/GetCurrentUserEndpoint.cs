using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Auth.Me;

namespace ServiceDesk.Api.Features.Auth.Me;

internal static class GetCurrentUserEndpoint
{
    public static void MapCurrentUser(this WebApplication app) =>
        app.MapGet("/api/auth/me", async (ClaimsPrincipal principal, ISender sender) =>
        {
            var user = await sender.Send(new GetCurrentUserQuery(principal.ToAuthenticatedUser().Id));
            return user is null ? Results.Unauthorized() : Results.Ok(user);
        }).RequireAuthorization();
}
