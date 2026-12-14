using Testcontainers.PostgreSql;
using Xunit;

namespace ServiceDesk.IntegrationTests.Support;

public sealed class PostgresDatabase : IAsyncLifetime
{
    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("servicedesk_regression")
        .WithUsername("servicedesk_test")
        .WithPassword("servicedesk_test_password")
        .Build();

    public string ConnectionString => database.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        try
        {
            await database.StartAsync();
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                "PostgreSQL integration tests require a running Docker daemon and access to postgres:16-alpine. " +
                "They create a disposable container and do not use the application's Compose database.", error);
        }
    }

    public ValueTask DisposeAsync() => database.DisposeAsync();
}
