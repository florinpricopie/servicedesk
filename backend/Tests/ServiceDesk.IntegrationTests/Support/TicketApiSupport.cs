using System.Net.Http.Json;
using ServiceDesk.Application.Features.Tickets.Models;

namespace ServiceDesk.IntegrationTests.Support;

internal static class TicketApiSupport
{
    public static readonly object TicketRequest = new
    {
        title = "  Test support request  ",
        description = "  Please help with this test issue.  ",
        category = "Technical",
        priority = "High"
    };

    public static async Task<TicketDto> CreateTicketAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/tickets", TicketRequest);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TicketDto>())!;
    }
}
