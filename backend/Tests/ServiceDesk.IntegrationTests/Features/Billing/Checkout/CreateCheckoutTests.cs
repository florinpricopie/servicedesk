using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.IntegrationTests.Features.Billing.Support;
using ServiceDesk.IntegrationTests.Support;
using Xunit;

namespace ServiceDesk.IntegrationTests.Features.Billing.Checkout;

public sealed class CreateCheckoutTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Checkout_persists_the_server_offer_and_does_not_grant_credits()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        using var client = await host.ClientFor(owner);
        var status = await client.GetFromJsonAsync<BillingStatusDto>("/api/billing/status", TestCancellation);
        Assert.Equal(new(true, 3), status);
        using var response = await client.PostAsync("/api/billing/checkout", null, TestCancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("https://checkout.stripe.com/test-session", (await response.Content.ReadFromJsonAsync<CheckoutDto>(TestCancellation))!.Url);
        var form = QueryHelpers.ParseQuery(host.CheckoutBody!);
        Assert.Equal(owner.Id.ToString(), form["client_reference_id"].ToString());
        Assert.Equal("payment", form["mode"].ToString());
        Assert.Equal("card", form["payment_method_types[0]"].ToString());
        Assert.Equal("2500", form["line_items[0][price_data][unit_amount]"].ToString());
        Assert.Equal("ron", form["line_items[0][price_data][currency]"].ToString());
        Assert.Equal("5 support credits", form["line_items[0][price_data][product_data][name]"].ToString());
        Assert.Equal("http://localhost:5173/?checkout=success&session_id={CHECKOUT_SESSION_ID}", form["success_url"].ToString());
        Assert.Equal("http://localhost:5173/?checkout=cancelled", form["cancel_url"].ToString());
        await using var db = host.Db();
        var purchase = await db.CreditPurchases.SingleAsync(p => p.SessionId == host.SessionId, TestCancellation);
        Assert.Equal((owner.Id, 2500L, "ron", 5), (purchase.UserId, purchase.AmountMinor, purchase.Currency, purchase.Credits));
        Assert.Null(purchase.CompletedAt);
        Assert.Equal(3, (await Fixture.UserStateAsync(owner.Id)).Credits);
    }

    [Fact]
    public async Task Authentication_roles_and_disabled_billing_keep_their_response_precedence()
    {
        using var host = new BillingTestHost(Fixture, enabled: false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.GetAsync("/api/billing/status", TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.PostAsync("/api/billing/checkout", null, TestCancellation)).StatusCode);
        var owner = await Fixture.CreateUserAsync("Client");
        using var client = await host.ClientFor(owner);
        Assert.Equal(new(false, 3), await client.GetFromJsonAsync<BillingStatusDto>("/api/billing/status", TestCancellation));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsync("/api/billing/checkout", null, TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await host.Send("{}", secret: null)).StatusCode);
        var agent = await Fixture.CreateUserAsync("Agent");
        using var agentClient = await host.ClientFor(agent);
        Assert.Equal(HttpStatusCode.Forbidden, (await agentClient.GetAsync("/api/billing/status", TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agentClient.PostAsync("/api/billing/checkout", null, TestCancellation)).StatusCode);
        Assert.Equal(0, host.ProviderCalls);
    }

    [Fact]
    public async Task Deleted_user_is_unauthorized_and_provider_is_not_called()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        using var client = await host.ClientFor(owner);
        await Fixture.DeleteUserAsync(owner.Id);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/billing/status", TestCancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/billing/checkout", null, TestCancellation)).StatusCode);
        Assert.Equal(0, host.ProviderCalls);
    }

    [Fact]
    public async Task Provider_failure_returns_502_without_persisting_a_purchase()
    {
        using var host = new BillingTestHost(Fixture, providerFails: true);
        var owner = await Fixture.CreateUserAsync("Client");
        using var client = await host.ClientFor(owner);
        using var response = await client.PostAsync("/api/billing/checkout", null, TestCancellation);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("Unable to create Stripe test checkout.", (await response.Content.ReadFromJsonAsync<ErrorResponse>(TestCancellation))!.Message);
        await using var db = host.Db();
        Assert.False(await db.CreditPurchases.AnyAsync(p => p.SessionId == host.SessionId, TestCancellation));
        Assert.Equal(3, (await Fixture.UserStateAsync(owner.Id)).Credits);
    }
}
