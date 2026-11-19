using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Billing.Results;
using ServiceDesk.Application.Features.Billing.Status;

namespace ServiceDesk;

internal static class GetBillingStatusEndpoint
{
    public static void MapBillingStatus(this RouteGroupBuilder billing) =>
        billing.MapGet("/status", async (ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetBillingStatusQuery(user), cancellationToken);
            if (result.Error == BillingError.Forbidden) return Results.Forbid();
            if (result.Error == BillingError.Unauthorized) return Results.Unauthorized();
            return Results.Ok(result.Value!);
        }).RequireAuthorization();
}
