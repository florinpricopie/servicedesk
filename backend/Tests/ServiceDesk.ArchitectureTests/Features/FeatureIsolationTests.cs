using ArchUnitNET.xUnit;
using ServiceDesk.Application;
using Xunit;
using static ArchUnitNET.Fluent.Slices.SliceRuleDefinition;
using static ServiceDesk.ArchitectureTests.ServiceArchitecture;

namespace ServiceDesk.ArchitectureTests.Features;

public sealed class FeatureIsolationTests
{
    [Fact]
    public void Http_features_are_independent() =>
        FeaturesUnder("ServiceDesk.Api.Features.")
            .Should().NotDependOnEachOther().Check(Model);

    [Fact]
    public void Operation_namespaces_within_a_feature_have_no_cycles()
    {
        const string prefix = "ServiceDesk.Application.Features.";
        var features = typeof(ApplicationAssembly).Assembly.GetTypes()
            .Select(t => t.Namespace)
            .Where(ns => ns?.StartsWith(prefix) == true)
            .Select(ns => ns![prefix.Length..].Split('.')[0]).Distinct();
        Assert.NotEmpty(features);
        foreach (var feature in features)
            Slices().Matching($"{prefix}{feature}.(**)").Should().BeFreeOfCycles().Check(Model);
    }
}
