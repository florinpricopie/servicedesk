namespace ServiceDesk.Domain;

// Persistent/public IDs: never renumber these members or reuse a retired ID.
public enum TicketStatus
{
    Open = 1,
    InProgress = 2,
    Resolved = 3
}

public static class TicketStatuses
{
    public static string Code(TicketStatus status) => Enum.IsDefined(status)
        ? status.ToString() : throw new ArgumentOutOfRangeException(nameof(status));

    public static TicketStatus? Parse(string? code) =>
        Enum.TryParse<TicketStatus>(code, out var status) && Enum.IsDefined(status) && status.ToString() == code
            ? status : null;

    public static TicketStatus? FromRequest(int? id, string? code)
    {
        var legacy = Parse(code);
        if (id is null) return legacy;
        if (!Enum.IsDefined(typeof(TicketStatus), id.Value)) return null;
        var status = (TicketStatus)id.Value;
        return code is null || legacy == status ? status : null;
    }
}
