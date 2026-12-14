namespace ServiceDesk.Infrastructure.Features.Billing;

internal static class CheckoutReturnUrl
{
    public static string ForSession(string successUrl)
    {
        var url = new Uri(successUrl);
        var query = url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => Uri.UnescapeDataString(part.Split('=', 2)[0]) != "session_id");
        // Keep Stripe's literal placeholder intact; Stripe substitutes it after payment.
        return url.GetLeftPart(UriPartial.Path) + "?" + string.Join("&", query.Append("session_id={CHECKOUT_SESSION_ID}")) + url.Fragment;
    }
}
