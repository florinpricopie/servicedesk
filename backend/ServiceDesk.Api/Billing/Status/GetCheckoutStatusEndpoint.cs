using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Billing.Results;
using ServiceDesk.Application.Features.Billing.Status;

namespace ServiceDesk;

internal static class GetCheckoutStatusEndpoint
{
    public static void MapCheckoutStatus(this RouteGroupBuilder billing) =>
        billing.MapGet("/checkouts/{sessionId}", async (string sessionId, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetCheckoutStatusQuery(sessionId, user), cancellationToken);
            if (result.Error == BillingError.Forbidden) return Results.Forbid();
            if (result.Error == BillingError.PurchaseNotFound) return Results.NotFound();
            return Results.Ok(result.Value!);
        }).RequireAuthorization();
}
