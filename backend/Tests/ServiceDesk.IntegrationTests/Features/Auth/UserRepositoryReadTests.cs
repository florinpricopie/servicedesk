using Microsoft.EntityFrameworkCore;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.Features.Auth;
using ServiceDesk.IntegrationTests.Support;
using Xunit;

namespace ServiceDesk.IntegrationTests.Features.Auth;

public sealed class UserRepositoryReadTests(PostgresDatabase database) : PostgresTest(database)
{
    [Fact]
    public async Task Simple_user_lookups_do_not_track_entities()
    {
        var user = await Fixture.CreateUserAsync("Client");
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        var users = new UserRepository(db);

        var found = await users.FindByIdAsync(user.Id, CancellationToken.None);
        Assert.Equal(user.Email, found?.Email);
        var lookup = new UserLookup(db);
        Assert.True(await lookup.ExistsAsync(user.Id, CancellationToken.None));
        Assert.False(await lookup.ExistsAsync(long.MaxValue, CancellationToken.None));
        Assert.Null(await lookup.FindNameByIdAsync(long.MaxValue, CancellationToken.None));
        Assert.Equal("Test Client", await lookup.FindNameByIdAsync(user.Id, CancellationToken.None));
        Assert.Null(await users.FindByIdAsync(long.MaxValue, CancellationToken.None));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
