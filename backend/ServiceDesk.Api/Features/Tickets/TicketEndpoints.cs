using ServiceDesk.Api.Features.Tickets.Cancel;
using ServiceDesk.Api.Features.Tickets.Claim;
using ServiceDesk.Api.Features.Tickets.Create;
using ServiceDesk.Api.Features.Tickets.Get;
using ServiceDesk.Api.Features.Tickets.List;
using ServiceDesk.Api.Features.Tickets.Reopen;
using ServiceDesk.Api.Features.Tickets.Resolve;

namespace ServiceDesk.Api.Features.Tickets;

internal static class TicketEndpoints
{
    public static void MapTicketEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapListTickets();
        api.MapGetTicket();
        api.MapCreateTicket();
        api.MapClaimTicket();
        api.MapResolveTicket();
        api.MapReopenTicket();
        api.MapCancelTicket();
    }
}
