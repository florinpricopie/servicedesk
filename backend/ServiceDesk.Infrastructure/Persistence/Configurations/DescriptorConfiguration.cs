using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Configurations;

internal abstract class DescriptorConfiguration<TEntity, TId> : IEntityTypeConfiguration<TEntity>
    where TEntity : Descriptor<TId> where TId : struct, Enum
{
    public virtual void Configure(EntityTypeBuilder<TEntity> builder)
    {
        builder.HasBaseType((Type?)null);
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasConversion<int>().ValueGeneratedNever();
        builder.Property(item => item.Code).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Name).HasMaxLength(128).IsRequired();
        builder.HasIndex(item => item.Code).IsUnique();
    }
}
