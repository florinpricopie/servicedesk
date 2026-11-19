namespace ServiceDesk;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapListTickets();
        api.MapGetTicket();
        api.MapCreateTicket();
        api.MapClaimTicket();
        api.MapResolveTicket();
    }
}
