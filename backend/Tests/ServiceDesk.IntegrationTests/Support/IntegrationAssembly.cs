using ServiceDesk.IntegrationTests.Support;
using Xunit;

[assembly: AssemblyFixture(typeof(PostgresDatabase))]
[assembly: CollectionBehavior(MaxParallelThreads = 4)]
