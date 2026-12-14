using Xunit;

namespace ServiceDesk.IntegrationTests.Support;

// xUnit creates a separate test instance for each fact and theory row.
[Trait("Category", "PostgresIntegration")]
public abstract class PostgresTest(PostgresDatabase database) : IAsyncLifetime
{
    protected static CancellationToken TestCancellation => TestContext.Current.CancellationToken;
    protected PostgresApiFixture Fixture { get; } = new(database);

    public ValueTask InitializeAsync() => Fixture.InitializeAsync();
    public ValueTask DisposeAsync() => Fixture.DisposeAsync();
}
