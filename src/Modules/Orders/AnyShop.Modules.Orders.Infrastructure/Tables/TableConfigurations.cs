using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Tables;

internal sealed class TableConfigurations : IEntityTypeConfiguration<TableCode>, IEntityTypeConfiguration<GuestRequest>
{
    public void Configure(EntityTypeBuilder<TableCode> builder)
    {
        builder.ToTable("table_codes");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(40);
        builder.Property(c => c.NameKey).HasMaxLength(80);
        builder.Property(c => c.Code).HasMaxLength(32);
        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => new { c.LocationId, c.NameKey }).IsUnique().HasFilter("ended_at IS NULL");
    }

    public void Configure(EntityTypeBuilder<GuestRequest> builder)
    {
        builder.ToTable("guest_requests");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.TableName).HasMaxLength(40);
        builder.Property(r => r.Lines).HasJsonColumn();
        builder.Property(r => r.Fingerprint).HasMaxLength(64);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Reason).HasMaxLength(200);
        builder.HasOne<TableCode>().WithMany().HasForeignKey(r => r.TableCodeId).OnDelete(DeleteBehavior.Restrict);
        // The shop forgets them all after some hours, so the table stays small.
        builder.HasIndex(r => r.CreatedAt);
        builder.HasIndex(r => r.LocationId);
    }
}
