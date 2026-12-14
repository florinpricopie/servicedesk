using MediatR;
using ServiceDesk.Application.Features.Billing.Results;
using ServiceDesk.Application.Features.Billing.Webhook;

namespace ServiceDesk.Api.Features.Billing.Webhook;

internal static class ProcessBillingWebhookEndpoint
{
    public static void MapBillingWebhook(this RouteGroupBuilder billing) =>
        billing.MapPost("/webhook", async (HttpRequest request, ISender sender, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
        {
            using var reader = new StreamReader(request.Body);
            var payload = await reader.ReadToEndAsync(cancellationToken);
            var error = await sender.Send(new ProcessBillingWebhookCommand(payload, request.Headers["Stripe-Signature"]), cancellationToken);
            if (error == WebhookError.Disabled) return Results.Json(new { message = "Stripe test webhook is not configured." }, statusCode: 503);
            if (error == WebhookError.InvalidSignature) return Results.BadRequest(new { message = "Invalid Stripe webhook signature." });
            if (error == WebhookError.LiveMode) return Results.BadRequest(new { message = "Live-mode events are not accepted." });
            if (error == WebhookError.PurchaseMismatch) return Results.BadRequest(new { message = "Checkout details do not match the purchase." });
            if (error == WebhookError.PurchasePending)
            {
                loggerFactory.CreateLogger("Billing").LogWarning("Webhook session not found yet.");
                return Results.StatusCode(503);
            }
            return Results.Ok();
        }).AllowAnonymous();
}
