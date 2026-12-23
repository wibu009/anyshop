using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Application;
using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

internal sealed class PendingChangeConfiguration : IEntityTypeConfiguration<PendingChange>
{
    public void Configure(EntityTypeBuilder<PendingChange> builder)
    {
        builder.ToTable("pending_changes");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(40);
        builder.Property(c => c.Summary).HasMaxLength(500);
        builder.Property(c => c.Content).HasColumnType("jsonb");
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasActor(c => c.RequestedBy, "requested_by");
        builder.HasIndex(c => c.Kind).IsUnique().HasFilter("status = 'Waiting'").HasDatabaseName(UniqueConstraints.WaitingChange);
    }
}
