using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Billing.Checkout;
using ServiceDesk.Application.Features.Billing.Results;

namespace ServiceDesk;

internal static class CreateCheckoutEndpoint
{
    public static void MapCreateCheckout(this RouteGroupBuilder billing) =>
        billing.MapPost("/checkout", async (ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new CreateCheckoutCommand(user), cancellationToken);
            if (result.Error == BillingError.Forbidden) return Results.Forbid();
            if (result.Error == BillingError.Unauthorized) return Results.Unauthorized();
            if (result.Error == BillingError.Disabled) return Results.Json(new { message = "Stripe test checkout is not configured." }, statusCode: 503);
            if (result.Error == BillingError.ProviderUnavailable) return Results.Json(new { message = "Unable to create Stripe test checkout." }, statusCode: 502);
            return Results.Ok(result.Value!);
        }).RequireAuthorization();
}
