namespace ServiceDesk.Api.Realtime;

internal static class TicketGroups
{
    public const string Agents = "agents";
    public static string Ticket(long id) => $"ticket:{id}";
    public static string User(long id) => $"user:{id}";
}
