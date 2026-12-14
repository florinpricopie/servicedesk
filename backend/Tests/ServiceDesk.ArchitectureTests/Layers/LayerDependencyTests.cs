using System.Reflection;
using ServiceDesk.Application;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;
using Xunit;
using static ServiceDesk.ArchitectureTests.ServiceArchitecture;

namespace ServiceDesk.ArchitectureTests.Layers;

public sealed class LayerDependencyTests
{
    private static readonly Assembly Application = typeof(ApplicationAssembly).Assembly;

    [Fact]
    public void Inner_layers_do_not_reference_adapters_or_transport()
    {
        foreach (var assembly in new[] { typeof(Ticket).Assembly, Application, typeof(AppDbContext).Assembly })
        {
            var references = assembly.GetReferencedAssemblies().Select(name => name.Name!).ToArray();
            Assert.DoesNotContain("ServiceDesk.Api", references);
            if (assembly == typeof(AppDbContext).Assembly) continue;

            Assert.DoesNotContain("ServiceDesk.Infrastructure", references);
            Assert.DoesNotContain("System.Security.Claims", references);
            Assert.DoesNotContain(references, name =>
                name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) ||
                name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ||
                name.StartsWith("Stripe", StringComparison.Ordinal));
        }

        Assert.All(typeof(Ticket).Assembly.GetReferencedAssemblies(),
            name => Assert.StartsWith("System.", name.Name));
    }

    [Fact]
    public void Api_does_not_bypass_use_cases_through_application_ports()
    {
        var violations =
            from type in Model.Types
            where type.Assembly.Name == "ServiceDesk.Api"
            from dependency in type.Dependencies
            let target = dependency.Target
            where target.Assembly.Name == "ServiceDesk.Application" &&
                  target is ArchUnitNET.Domain.Interface
            select $"{type.FullName} -> {target.FullName}";

        var failures = violations.Distinct().ToArray();
        if (failures.Length > 0) Assert.Fail(string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Api_keeps_Stripe_in_infrastructure_and_limits_direct_EF_access()
    {
        Assert.DoesNotContain(typeof(Program).Assembly.GetReferencedAssemblies(),
            name => name.Name!.StartsWith("Stripe"));
        string[] exceptions = [
            "ServiceDesk.Api.Configuration.DatabaseInitialization",
            "ServiceDesk.Api.Development.DemoData",
            "ServiceDesk.Api.Features.Descriptors.DescriptorEndpoints"
        ];
        var violations =
            from type in Model.Types
            where type.Assembly.Name == "ServiceDesk.Api" && !exceptions.Contains(type.FullName)
            from dependency in type.Dependencies
            let target = dependency.Target.FullName
            where target.StartsWith("Microsoft.EntityFrameworkCore.") || target == typeof(AppDbContext).FullName
            select $"{type.FullName} -> {target}";
        Assert.Empty(violations.Distinct());
    }
}
