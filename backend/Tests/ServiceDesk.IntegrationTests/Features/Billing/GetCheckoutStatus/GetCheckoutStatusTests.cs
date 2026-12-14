using System.Net;
using System.Net.Http.Json;
using ServiceDesk.Application.Features.Billing.Models;
using ServiceDesk.IntegrationTests.Features.Billing.Support;
using ServiceDesk.IntegrationTests.Support;
using Xunit;

namespace ServiceDesk.IntegrationTests.Features.Billing.GetCheckoutStatus;

public sealed class GetCheckoutStatusTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Only_the_owner_can_read_completion_and_reading_does_not_grant_credits()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        var path = $"/api/billing/checkouts/{host.SessionId}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.GetAsync(path, TestCancellation)).StatusCode);
        using var other = await host.ClientFor(await Fixture.CreateUserAsync("Client"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path, TestCancellation)).StatusCode);
        using var agent = await host.ClientFor(await Fixture.CreateUserAsync("Agent"));
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync(path, TestCancellation)).StatusCode);
        using var client = await host.ClientFor(owner);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/billing/checkouts/cs_unknown", TestCancellation)).StatusCode);
        Assert.False((await client.GetFromJsonAsync<CheckoutStatusDto>(path, TestCancellation))!.Completed);
        Assert.Equal(3, (await Fixture.UserStateAsync(owner.Id)).Credits);
        using var webhook = await host.Send(host.Payload(owner.Id));
        Assert.Equal(HttpStatusCode.OK, webhook.StatusCode);
        Assert.True((await client.GetFromJsonAsync<CheckoutStatusDto>(path, TestCancellation))!.Completed);
        Assert.True((await client.GetFromJsonAsync<CheckoutStatusDto>(path, TestCancellation))!.Completed);
        Assert.Equal(8, (await Fixture.UserStateAsync(owner.Id)).Credits);
        using var disabled = new BillingTestHost(Fixture, enabled: false);
        using var restored = await disabled.ClientFor(owner);
        Assert.True((await restored.GetFromJsonAsync<CheckoutStatusDto>(path, TestCancellation))!.Completed);
        Assert.Equal(0, disabled.ProviderCalls);
    }
}
