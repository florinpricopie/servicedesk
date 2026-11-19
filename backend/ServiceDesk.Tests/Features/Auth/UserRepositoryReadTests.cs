using Microsoft.EntityFrameworkCore;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.Users;
using ServiceDesk.Tests.Support;
using Xunit;

namespace ServiceDesk.Tests.Features.Auth;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class UserRepositoryReadTests(PostgresApiFixture fixture)
{
    [Fact]
    public async Task Simple_user_lookups_do_not_track_entities()
    {
        var user = await fixture.CreateUserAsync("Client");
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        var users = new UserRepository(db);

        var found = await users.FindByIdAsync(user.Id, CancellationToken.None);
        Assert.Equal(user.Email, found?.Email);
        Assert.Equal("Test Client", await users.FindNameByIdAsync(user.Id, CancellationToken.None));
        Assert.Null(await users.FindByIdAsync(long.MaxValue, CancellationToken.None));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
