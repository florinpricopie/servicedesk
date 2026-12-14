using ArchUnitNET.Domain.Dependencies;
using MediatR;
using ServiceDesk.Application;
using Xunit;
using static ServiceDesk.ArchitectureTests.ServiceArchitecture;

namespace ServiceDesk.ArchitectureTests.Conventions;

public sealed class QueryDependencyTests
{
    [Fact]
    public void Query_handlers_only_use_read_operations()
    {
        var handlers = typeof(ApplicationAssembly).Assembly.GetTypes()
            .Where(type => type.GetInterfaces().Any(IsQueryHandler))
            .Select(type => type.FullName).ToHashSet();
        Assert.NotEmpty(handlers);

        foreach (var name in handlers)
        {
            var handler = Assert.Single(Model.Classes, type => type.FullName == name);
            Assert.DoesNotContain(handler.Dependencies, edge => edge.Target.Name.EndsWith("Command"));
            foreach (var call in handler.Dependencies.OfType<MethodCallDependency>().Where(IsPortCall))
            {
                // Shared ports expose reads and writes. Review every new read verb explicitly.
                var method = call.TargetMember.Name;
                if (!method.StartsWith("Find") && !method.StartsWith("List") &&
                    !method.StartsWith("Exists") && !method.StartsWith("get_"))
                    Assert.Fail($"{name} -> {call.TargetMember.FullName}");
            }
        }
    }

    private static bool IsPortCall(MethodCallDependency call) =>
        call.Target is ArchUnitNET.Domain.Interface &&
        call.Target.FullName.StartsWith("ServiceDesk.Application.") &&
        (call.Target.FullName.Contains(".Persistence.") ||
         call.Target.FullName.Contains(".Gateways.") ||
         call.Target.FullName.Contains(".Contracts."));

    private static bool IsQueryHandler(Type contract) =>
        contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>) &&
        contract.GenericTypeArguments[0].Name.EndsWith("Query");
}
