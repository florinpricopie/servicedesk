using ArchUnitNET.Domain;
using Xunit;
using static ServiceDesk.ArchitectureTests.ServiceArchitecture;

namespace ServiceDesk.ArchitectureTests.Conventions;

public sealed class BusinessRuleTests
{
    [Fact]
    public void Business_rules_do_not_use_persistence_or_external_services()
    {
        var violations =
            from rule in Model.Classes
            where rule.FullName.StartsWith("ServiceDesk.Application.") && rule.Name.EndsWith("Rules")
            from dependency in rule.Dependencies
            let target = dependency.Target
            where target.FullName.Contains(".Persistence.") || target.FullName.Contains(".Gateways.") ||
                  target.Name.EndsWith("Repository") ||
                  (target is Interface && target.FullName.Contains(".Contracts."))
            select $"{rule.FullName} -> {target.FullName}";
        Assert.Empty(violations.Distinct());
    }
}
