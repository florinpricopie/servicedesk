using Microsoft.AspNetCore.SignalR;

namespace ServiceDesk.Api.Realtime;

internal sealed class RealtimePublisher(IHubContext<TicketHub> hub)
{
    // A handler has already committed. Preserve send order even if the HTTP caller disconnects.
    public async Task PublishAsync(IEnumerable<RealtimeDelivery> deliveries)
    {
        foreach (var delivery in deliveries)
            await hub.Clients.Group(delivery.Group).SendAsync(delivery.Event, delivery.Payload);
    }
}
