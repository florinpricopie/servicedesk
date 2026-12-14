using ArchUnitNET.Domain;
using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.Loader;
using ServiceDesk.Application;
using ServiceDesk.Infrastructure;

namespace ServiceDesk.ArchitectureTests;

internal static class ServiceArchitecture
{
    internal static readonly Architecture Model = new ArchLoader()
        .LoadAssemblies(typeof(Program).Assembly, typeof(ApplicationAssembly).Assembly,
            typeof(AppDbContext).Assembly, typeof(ServiceDesk.Domain.Ticket).Assembly)
        .Build();

    // Group an entire feature, including nested operation namespaces, into one slice.
    internal static GivenSlices FeaturesUnder(string prefix)
    {
        var creator = new SliceRuleCreator();
        creator.SetSliceAssignment(new SliceAssignment(type =>
        {
            var ns = type.Namespace.FullName;
            return ns.StartsWith(prefix, StringComparison.Ordinal)
                ? SliceIdentifier.Of(ns[prefix.Length..].Split('.')[0])
                : SliceIdentifier.Ignore();
        }, $"features under {prefix}"));
        return new GivenSlices(creator);
    }
}
