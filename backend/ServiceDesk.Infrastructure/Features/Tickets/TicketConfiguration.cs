using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Tickets;

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.Property(ticket => ticket.StatusId).HasConversion<int>();
        builder.HasOne(ticket => ticket.StatusDescriptor).WithMany()
            .HasForeignKey(ticket => ticket.StatusId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(ticket => ticket.CreatedBy).WithMany()
            .HasForeignKey(ticket => ticket.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(ticket => ticket.AssignedTo).WithMany()
            .HasForeignKey(ticket => ticket.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(ticket => new { ticket.StatusId, ticket.AssignedToId });
    }
}
