namespace ServiceDesk.Api.Features.Tickets.Create;

public sealed record CreateTicketRequest(string Title, string Description, string Category, string Priority);
