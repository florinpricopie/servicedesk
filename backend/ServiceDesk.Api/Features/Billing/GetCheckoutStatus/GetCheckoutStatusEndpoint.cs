using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Billing.GetCheckoutStatus;

namespace ServiceDesk.Api.Features.Billing.GetCheckoutStatus;

internal static class GetCheckoutStatusEndpoint
{
    public static void MapCheckoutStatus(this RouteGroupBuilder billing) =>
        billing.MapGet("/checkouts/{sessionId}", async (string sessionId, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetCheckoutStatusQuery(sessionId, user.ToAuthenticatedUser()), cancellationToken);
            if (result.Error == GetCheckoutStatusError.Forbidden) return Results.Forbid();
            if (result.Error == GetCheckoutStatusError.PurchaseNotFound) return Results.NotFound();
            return Results.Ok(result.Value);
        }).RequireAuthorization();
}
