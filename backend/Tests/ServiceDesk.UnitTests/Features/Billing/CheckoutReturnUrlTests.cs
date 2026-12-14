using ServiceDesk.Infrastructure.Features.Billing;
using Xunit;

namespace ServiceDesk.UnitTests.Features.Billing;

public sealed class CheckoutReturnUrlTests
{
    [Theory]
    [InlineData("http://localhost:5173/", "http://localhost:5173/?session_id={CHECKOUT_SESSION_ID}")]
    [InlineData("http://localhost:5173/?checkout=success#requests", "http://localhost:5173/?checkout=success&session_id={CHECKOUT_SESSION_ID}#requests")]
    [InlineData("https://example.com/?session_id=old&keep=yes", "https://example.com/?keep=yes&session_id={CHECKOUT_SESSION_ID}")]
    [InlineData("https://example.com/?session_id={CHECKOUT_SESSION_ID}", "https://example.com/?session_id={CHECKOUT_SESSION_ID}")]
    public void Session_placeholder_is_added_once_while_preserving_other_query_and_fragment(string input, string expected) =>
        Assert.Equal(expected, CheckoutReturnUrl.ForSession(input));
}
