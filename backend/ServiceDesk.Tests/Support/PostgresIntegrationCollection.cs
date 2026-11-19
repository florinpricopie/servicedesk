using Xunit;

namespace ServiceDesk.Tests.Support;

[CollectionDefinition(PostgresIntegrationCollection.Name)]
public sealed class PostgresIntegrationCollection : ICollectionFixture<PostgresApiFixture>
{
    public const string Name = "PostgresIntegration";
}
