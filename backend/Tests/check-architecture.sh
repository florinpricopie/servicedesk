#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp global.json "$work/"
tar --exclude=bin --exclude=obj -cf - backend | tar -xf - -C "$work"
cd "$work"

# Exercise signatures, type tokens and calls after await in a disposable copy.
cat >backend/ServiceDesk.Application/Features/Chat/BoundaryProbe.cs <<'CS'
using ServiceDesk.Application.Features.Tickets.Persistence;

namespace ServiceDesk.Application.Features.Chat;

internal sealed record SignatureProbe(ITicketRepository Repository);

internal static class AsyncProbe
{
    internal static async Task Invalid(object value)
    {
        await Task.Yield();
        ((ITicketRepository)value).UpdateStatus(null!);
    }
}

internal static class BoundaryProbe
{
    internal static Type Invalid() => typeof(Tickets.Persistence.ITicketRepository);
}
CS

# Both imports are allowed individually. Only grouping by feature reveals the cycle.
cat >backend/ServiceDesk.Application/Features/CycleProbe.cs <<'CS'
namespace ServiceDesk.Application.Features.Left.Contracts { internal record Data; }
namespace ServiceDesk.Application.Features.Right.Contracts { internal record Data; }
namespace ServiceDesk.Application.Features.Left.Read { internal record ReadProbe(Right.Contracts.Data Value); }
namespace ServiceDesk.Application.Features.Right.List { internal record ListProbe(Left.Contracts.Data Value); }
CS

cat >backend/ServiceDesk.Application/Features/Chat/ExposedRules.cs <<'CS'
namespace ServiceDesk.Application.Features.Chat;
public static class ExposedRules { }
CS

cat >backend/ServiceDesk.Api/Features/Tickets/PersistenceProbe.cs <<'CS'
using ServiceDesk.Application.Features.Tickets.Persistence;

namespace ServiceDesk.Api.Features.Tickets;
internal sealed record PersistenceProbe(ITicketRepository Repository);
CS

if dotnet test backend/Tests/ServiceDesk.ArchitectureTests -c Release \
    --filter 'FullyQualifiedName~FeatureBoundaryTests|FullyQualifiedName~VisibilityTests|FullyQualifiedName~LayerDependencyTests' >probe.log 2>&1; then
    echo "Architecture tests accepted forbidden dependencies." >&2
    exit 1
fi

require_evidence() {
    if ! grep -F "$1" probe.log; then
        cat probe.log >&2
        exit 1
    fi
}

for probe in BoundaryProbe AsyncProbe SignatureProbe; do
    require_evidence "$probe -> ServiceDesk.Application.Features.Tickets.Persistence.ITicketRepository"
done
require_evidence 'Left -> Right'
require_evidence 'Right -> Left'
require_evidence 'Unexpected public implementation: ServiceDesk.Application.Features.Chat.ExposedRules'
require_evidence 'PersistenceProbe -> ServiceDesk.Application.Features.Tickets.Persistence.ITicketRepository'
