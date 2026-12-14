using Npgsql;

namespace ServiceDesk.IntegrationTests.Support;

internal sealed class TestSchema(PostgresDatabase database) : IAsyncDisposable
{
    private readonly string name = $"test_{Guid.NewGuid():N}";

    // One-use search paths must not leave a separate idle connection pool per case.
    public string ConnectionString => new NpgsqlConnectionStringBuilder(database.ConnectionString)
    {
        SearchPath = name,
        Pooling = false
    }.ConnectionString;

    public Task CreateAsync() => ExecuteAsync($"CREATE SCHEMA {name}");

    public async ValueTask DisposeAsync() => await ExecuteAsync($"DROP SCHEMA IF EXISTS {name} CASCADE");

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
