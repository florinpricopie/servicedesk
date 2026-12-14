using ServiceDesk.IntegrationTests.Support;
using System.Net.Http.Json;
using System.Net;
using Xunit;

namespace ServiceDesk.IntegrationTests.Features.Auth.Me;

public sealed class GetCurrentUserTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Valid_token_for_a_deleted_user_is_rejected_by_me()
    {
        var user = await Fixture.CreateUserAsync("Client");
        using var client = await Fixture.ClientForAsync(user);
        await Fixture.DeleteUserAsync(user.Id);
        using var response = await client.GetAsync("/api/auth/me", TestCancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
