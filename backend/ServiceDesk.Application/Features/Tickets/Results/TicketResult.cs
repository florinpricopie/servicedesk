namespace ServiceDesk.Application.Features.Tickets.Results;

public sealed record TicketResult<T>(T? Value, TicketError? Error) where T : class
{
    public static TicketResult<T> Success(T value) => new(value, null);
    public static TicketResult<T> Failure(TicketError error) => new(null, error);
}
