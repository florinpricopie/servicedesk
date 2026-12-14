using ArchUnitNET.xUnit;
using Xunit;
using static ServiceDesk.ArchitectureTests.ServiceArchitecture;

namespace ServiceDesk.ArchitectureTests.Features;

public sealed class FeatureBoundaryTests
{
    private const string Prefix = "ServiceDesk.Application.Features.";

    [Fact]
    public void Features_only_import_other_features_contracts()
    {
        var violations =
            from type in Model.Types
            let owner = Feature(type.FullName)
            from dependency in type.Dependencies
            let target = dependency.Target.FullName
            let module = Feature(target)
            where module != null &&
                (type.FullName.StartsWith("ServiceDesk.Application.Common.") ||
                 owner != null && owner != module && !target.StartsWith($"{Prefix}{module}.Contracts."))
            select $"{type.FullName} -> {target}";

        var failures = violations.Distinct().ToArray();
        if (failures.Length > 0) Assert.Fail(string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Application_features_have_no_cycles() =>
        FeaturesUnder(Prefix)
            .Should().BeFreeOfCycles().Check(Model);

    private static string? Feature(string name) =>
        name.StartsWith(Prefix) ? name[Prefix.Length..].Split('.')[0] : null;
}
