using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Billing.GetBalance;

namespace ServiceDesk.Api.Features.Billing.GetBalance;

internal static class GetBillingStatusEndpoint
{
    public static void MapBillingStatus(this RouteGroupBuilder billing) =>
        billing.MapGet("/status", async (ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetBillingStatusQuery(user.ToAuthenticatedUser()), cancellationToken);
            if (result.Error == GetBillingStatusError.Forbidden) return Results.Forbid();
            if (result.Error == GetBillingStatusError.Unauthorized) return Results.Unauthorized();
            return Results.Ok(result.Value);
        }).RequireAuthorization();
}
