namespace ServiceDesk;

public sealed record CreateTicketRequest(string Title, string Description, string Category, string Priority);
