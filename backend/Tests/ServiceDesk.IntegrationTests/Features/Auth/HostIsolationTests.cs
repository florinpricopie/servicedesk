using System.Net;
using ServiceDesk.IntegrationTests.Support;
using Xunit;

namespace ServiceDesk.IntegrationTests.Features.Auth;

public sealed class HostIsolationTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Hosts_using_the_same_database_only_accept_their_own_sessions()
    {
        var user = await Fixture.CreateUserAsync("Client");
        await using var first = new TestApplicationFactory(Fixture.ConnectionString, "first-isolated-test-only-signing-key");
        await using var second = new TestApplicationFactory(Fixture.ConnectionString, "second-isolated-test-only-signing-key");
        using var a = await first.ClientForAsync(user);
        using var b = await second.ClientForAsync(user);

        using var firstSession = await a.GetAsync("/api/auth/me", TestCancellation);
        using var secondSession = await b.GetAsync("/api/auth/me", TestCancellation);
        Assert.Equal(HttpStatusCode.OK, firstSession.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondSession.StatusCode);
        a.DefaultRequestHeaders.Authorization = b.DefaultRequestHeaders.Authorization;
        using var foreignSession = await a.GetAsync("/api/auth/me", TestCancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, foreignSession.StatusCode);
    }
}
