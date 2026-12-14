namespace ServiceDesk.Domain;

// Persistent/public IDs: never renumber these members or reuse a retired ID.
public enum TicketStatus
{
    Open = 1,
    InProgress = 2,
    Resolved = 3,
    Cancelled = 4
}
