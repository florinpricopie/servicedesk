using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceDesk.IntegrationTests.Features.Billing.Support;
using ServiceDesk.IntegrationTests.Support;
using Xunit;
using static ServiceDesk.IntegrationTests.Support.TicketApiSupport;

namespace ServiceDesk.IntegrationTests.Features.Billing.Webhook;

public sealed class ProcessBillingWebhookTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Concurrent_deliveries_and_later_replays_credit_a_session_only_once()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        var payload = host.Payload(owner.Id);
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => host.Send(payload)));
        foreach (var response in responses) { using (response) Assert.Equal(HttpStatusCode.OK, response.StatusCode); }
        Assert.Equal(8, (await Fixture.UserStateAsync(owner.Id)).Credits);
        await using var db = host.Db();
        var completed = await db.CreditPurchases.Where(p => p.SessionId == host.SessionId).Select(p => p.CompletedAt).SingleAsync(TestCancellation);
        Assert.NotNull(completed);
        // A different event ID for the same session is also a replay.
        using var replay = await host.Send(host.Payload(owner.Id));
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(completed, await db.CreditPurchases.Where(p => p.SessionId == host.SessionId).Select(p => p.CompletedAt).SingleAsync(TestCancellation));
        Assert.Equal(8, (await Fixture.UserStateAsync(owner.Id)).Credits);
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("currency")]
    [InlineData("owner")]
    public async Task Mismatched_payment_details_leave_purchase_and_credits_unchanged(string field)
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        using var response = await host.Send(host.Payload(field == "owner" ? owner.Id + 100000 : owner.Id,
            amount: field == "amount" ? 1 : 2500, currency: field == "currency" ? "usd" : "ron"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertUnchanged(host, owner.Id);
    }

    [Theory]
    [InlineData("checkout.session.expired", "paid", "payment", "checkout.session")]
    [InlineData("checkout.session.completed", "unpaid", "payment", "checkout.session")]
    [InlineData("checkout.session.completed", "paid", "subscription", "checkout.session")]
    [InlineData("checkout.session.completed", "paid", "payment", "customer")]
    public async Task Unrelated_or_unpaid_events_are_acknowledged_without_granting_credits(string type, string paymentStatus, string mode, string objectType)
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        using var response = await host.Send(host.Payload(owner.Id, type: type, paymentStatus: paymentStatus, mode: mode, objectType: objectType));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertUnchanged(host, owner.Id);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("incorrect")]
    [InlineData("expired")]
    public async Task Invalid_signatures_are_rejected_before_any_writes(string kind)
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        using var response = await host.Send(host.Payload(owner.Id),
            secret: kind == "missing" ? null : kind == "incorrect" ? "wrong-secret" : BillingTestHost.WebhookSecret,
            timestamp: kind == "expired" ? DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds() : null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertUnchanged(host, owner.Id);
    }

    [Fact]
    public async Task Live_events_are_rejected_even_with_a_valid_signature()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        using var response = await host.Send(host.Payload(owner.Id, live: true));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertUnchanged(host, owner.Id);
    }

    [Fact]
    public async Task Missing_local_purchase_returns_503_and_can_succeed_on_retry()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        var payload = host.Payload(owner.Id);
        using var early = await host.Send(payload);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, early.StatusCode);
        Assert.Equal(3, (await Fixture.UserStateAsync(owner.Id)).Credits);
        await host.SeedPurchase(owner.Id);
        using var retry = await host.Send(payload);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(8, (await Fixture.UserStateAsync(owner.Id)).Credits);
    }

    [Fact]
    public async Task Fulfillment_uses_the_purchased_offer_even_if_current_configuration_differs()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id, amount: 5000, currency: "usd", credits: 7);
        using var response = await host.Send(host.Payload(owner.Id, amount: 5000, currency: "USD"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(10, (await Fixture.UserStateAsync(owner.Id)).Credits);
    }

    [Fact]
    public async Task Credit_failure_rolls_back_completion_and_allows_a_later_retry()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        await using var db = host.Db();
        // A real PostgreSQL failure occurs after the conditional completion update.
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Users\" ADD CONSTRAINT \"Regression_Reject_Billing_Credits\" CHECK (\"SupportCredits\" <= 3) NOT VALID", TestCancellation);
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => host.Send(host.Payload(owner.Id)));
            await AssertUnchanged(host, owner.Id);
        }
        finally { await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Users\" DROP CONSTRAINT \"Regression_Reject_Billing_Credits\"", TestCancellation); }
        using var retry = await host.Send(host.Payload(owner.Id));
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(8, (await Fixture.UserStateAsync(owner.Id)).Credits);
    }

    [Fact]
    public async Task Concurrent_ticket_debit_and_purchase_grant_preserve_both_changes()
    {
        using var host = new BillingTestHost(Fixture);
        var owner = await Fixture.CreateUserAsync("Client");
        await host.SeedPurchase(owner.Id);
        using var client = await host.ClientFor(owner);
        var grant = host.Send(host.Payload(owner.Id));
        var debit = client.PostAsJsonAsync("/api/tickets", TicketRequest, TestCancellation);
        await Task.WhenAll(grant, debit);
        using var granted = await grant;
        using var created = await debit;
        Assert.Equal(HttpStatusCode.OK, granted.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal((7, 1), await Fixture.UserStateAsync(owner.Id));
    }

    private async Task AssertUnchanged(BillingTestHost host, long owner)
    {
        Assert.Equal(3, (await Fixture.UserStateAsync(owner)).Credits);
        await using var db = host.Db();
        Assert.Null(await db.CreditPurchases.Where(p => p.SessionId == host.SessionId).Select(p => p.CompletedAt).SingleAsync());
    }
}
