using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure.Configurations;
using ServiceDesk.Infrastructure.StaticData;

namespace ServiceDesk.Infrastructure.Features.Tickets;

internal sealed class TicketStatusDescriptorConfiguration : DescriptorConfiguration<TicketStatusDescriptor, TicketStatus>
{
    public override void Configure(EntityTypeBuilder<TicketStatusDescriptor> builder)
    {
        base.Configure(builder);
        builder.ToTable("TicketStatuses");
        builder.HasData(DescriptorData.TicketStatuses);
    }
}
