namespace ServiceDesk.Domain;

public sealed class TicketStatusDescriptor : Descriptor<TicketStatus>
{
    public TicketStatusDescriptor() { }
    public TicketStatusDescriptor(TicketStatus id, string code, string name)
    {
        Id = id;
        Code = code;
        Name = name;
    }
}
