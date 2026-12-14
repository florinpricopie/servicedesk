using System.Security.Claims;
using MediatR;
using ServiceDesk.Api.Identity;
using ServiceDesk.Application.Features.Billing.Checkout;

namespace ServiceDesk.Api.Features.Billing.Checkout;

internal static class CreateCheckoutEndpoint
{
    public static void MapCreateCheckout(this RouteGroupBuilder billing) =>
        billing.MapPost("/checkout", async (ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new CreateCheckoutCommand(user.ToAuthenticatedUser()), cancellationToken);
            if (result.Error == CreateCheckoutError.Forbidden) return Results.Forbid();
            if (result.Error == CreateCheckoutError.Unauthorized) return Results.Unauthorized();
            if (result.Error == CreateCheckoutError.Disabled) return Results.Json(new { message = "Stripe test checkout is not configured." }, statusCode: 503);
            if (result.Error == CreateCheckoutError.ProviderUnavailable) return Results.Json(new { message = "Unable to create Stripe test checkout." }, statusCode: 502);
            return Results.Ok(result.Value);
        }).RequireAuthorization();
}
