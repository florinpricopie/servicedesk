using ServiceDesk.Application;
using ServiceDesk.Infrastructure;
using Xunit;

namespace ServiceDesk.ArchitectureTests.Conventions;

public sealed class RepositoryConventionTests
{
    [Fact]
    public void Repositories_and_queries_implement_their_own_features_persistence_ports()
    {
        var adapters = typeof(AppDbContext).Assembly.GetTypes()
            .Where(type => type.IsClass && (type.Name.EndsWith("Repository") || type.Name.EndsWith("Queries")));
        Assert.NotEmpty(adapters);
        foreach (var adapter in adapters)
        {
            const string prefix = "ServiceDesk.Infrastructure.Features.";
            Assert.StartsWith(prefix, adapter.Namespace);
            var feature = adapter.Namespace![prefix.Length..].Split('.')[0];
            var port = $"ServiceDesk.Application.Features.{feature}.Persistence.I{adapter.Name}";
            Assert.Contains(adapter.GetInterfaces(), contract =>
                contract.Assembly == typeof(ApplicationAssembly).Assembly && contract.FullName == port);
        }
    }
}
