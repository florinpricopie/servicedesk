using System.Net;
using System.Net.Http.Json;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.Tests.Features.Billing.Support;
using ServiceDesk.Tests.Support;
using Xunit;

namespace ServiceDesk.Tests.Features.Billing;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class CheckoutStatusTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Only_the_owner_can_read_completion_and_reading_does_not_grant_credits()
    {
        using var host = new BillingTestHost(fixture);
        var owner = await fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        var path = $"/api/billing/checkouts/{host.SessionId}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.GetAsync(path)).StatusCode);
        using var other = await host.ClientFor(await fixture.CreateUserAsync("Client"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        using var agent = await host.ClientFor(await fixture.CreateUserAsync("Agent"));
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync(path)).StatusCode);
        using var client = await host.ClientFor(owner);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/billing/checkouts/cs_unknown")).StatusCode);
        Assert.False((await client.GetFromJsonAsync<CheckoutStatusDto>(path))!.Completed);
        Assert.Equal(3, (await fixture.UserStateAsync(owner.Id)).Credits);
        using var webhook = await host.Send(host.Payload(owner.Id));
        Assert.Equal(HttpStatusCode.OK, webhook.StatusCode);
        Assert.True((await client.GetFromJsonAsync<CheckoutStatusDto>(path))!.Completed);
        Assert.True((await client.GetFromJsonAsync<CheckoutStatusDto>(path))!.Completed);
        Assert.Equal(8, (await fixture.UserStateAsync(owner.Id)).Credits);
        using var disabled = new BillingTestHost(fixture, enabled: false);
        using var restored = await disabled.ClientFor(owner);
        Assert.True((await restored.GetFromJsonAsync<CheckoutStatusDto>(path))!.Completed);
        Assert.Equal(0, disabled.ProviderCalls);
    }
}
