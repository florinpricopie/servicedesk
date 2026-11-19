namespace ServiceDesk;

public sealed record UpdateStatusRequest(string? Status = null, int? StatusId = null);
