namespace ServiceDesk.Domain;

// Shared shape only: each descriptor has its own table and typed primary key.
public abstract class Descriptor<TId> where TId : struct, Enum
{
    public TId Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
