using Microsoft.EntityFrameworkCore;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;

namespace ServiceDesk.Api.Features.Descriptors;

// Read-only static catalogs share one endpoint pattern, without feature handlers.
internal static class DescriptorEndpoints
{
    public static void MapDescriptorEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization().WithTags("Descriptors");
        MapCatalog<TicketStatusDescriptor, TicketStatus>(api, "/tickets/statuses");
    }

    private static void MapCatalog<TEntity, TId>(RouteGroupBuilder api, string route)
        where TEntity : Descriptor<TId> where TId : struct, Enum =>
        api.MapGet(route, async (AppDbContext db, CancellationToken cancellationToken) =>
            await db.Set<TEntity>().AsNoTracking().OrderBy(item => item.Id)
                .Select(item => new DescriptorResponse<TId>(item.Id, item.Code, item.Name))
                .ToListAsync(cancellationToken));

    private sealed record DescriptorResponse<TId>(TId Id, string Code, string Name);
}
