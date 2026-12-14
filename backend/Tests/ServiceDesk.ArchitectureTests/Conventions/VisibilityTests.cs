using System.Reflection;
using System.Runtime.CompilerServices;
using MediatR;
using ServiceDesk.Application;
using ServiceDesk.Infrastructure;
using Xunit;

namespace ServiceDesk.ArchitectureTests.Conventions;

public sealed class VisibilityTests
{
    private static readonly Assembly Application = typeof(ApplicationAssembly).Assembly;
    private static readonly Assembly Infrastructure = typeof(AppDbContext).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;

    [Fact]
    public void Application_implementation_types_are_internal()
    {
        foreach (var type in Application.GetExportedTypes())
        {
            if (type.Name.EndsWith("Handler") || type.Name.EndsWith("Rules") ||
                type.Name.EndsWith("Mapping") || type.Name is "ConversationAccess" or "PaymentDecision" ||
                type.GetInterfaces().Any(IsHandler))
                Assert.Fail($"Unexpected public implementation: {type.FullName}");
        }
    }

    [Fact]
    public void Infrastructure_exports_only_composition_and_EF_entry_points()
    {
        foreach (var type in Infrastructure.GetExportedTypes())
        {
            if (type == typeof(DependencyInjection) || type == typeof(AppDbContext) ||
                type == typeof(AppDbContextFactory) ||
                type.IsSubclassOf(typeof(Microsoft.EntityFrameworkCore.Migrations.Migration))) continue;
            Assert.Fail($"Unexpected public implementation: {type.FullName}");
        }
    }

    [Fact]
    public void Api_exports_only_the_host_and_HTTP_requests()
    {
        foreach (var type in Api.GetExportedTypes())
        {
            if (type == typeof(Program)) continue;
            Assert.StartsWith("ServiceDesk.Api.Features.", type.Namespace);
            Assert.EndsWith("Request", type.Name);
        }
    }

    [Fact]
    public void Only_designated_test_assemblies_can_access_internals()
    {
        foreach (var assembly in new[] { Application, Infrastructure, Api })
        {
            foreach (var friend in assembly.GetCustomAttributes<InternalsVisibleToAttribute>())
            {
                if (assembly == Infrastructure && friend.AssemblyName == "ServiceDesk.IntegrationTests") continue;
                Assert.Equal("ServiceDesk.UnitTests", friend.AssemblyName);
            }
        }
    }

    private static bool IsHandler(Type contract) => contract.IsGenericType &&
        (contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>) ||
         contract.GetGenericTypeDefinition() == typeof(IRequestHandler<>));
}
