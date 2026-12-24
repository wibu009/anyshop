using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Offline;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Offline;

internal sealed class OfflineConfigurations : IEntityTypeConfiguration<OfflineTill>, IEntityTypeConfiguration<OfflineSale>
{
    public void Configure(EntityTypeBuilder<OfflineTill> builder)
    {
        builder.ToTable("offline_tills");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(50);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(t => t.Prefix);
        builder.HasActor(t => t.RequestedBy, "requested_by");
        builder.HasIndex(t => t.Number).IsUnique();
    }

    public void Configure(EntityTypeBuilder<OfflineSale> builder)
    {
        builder.ToTable("offline_sales");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Number).HasMaxLength(30);
        builder.Property(s => s.Fingerprint).HasMaxLength(64);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.ReviewNote).HasMaxLength(300);
        builder.Ignore(s => s.NeedsReview);
        builder.Ignore(s => s.Seller);
        builder.HasActor(s => s.ReceivedBy, "received_by");
        builder.HasActor(s => s.ReviewedBy!, "reviewed_by");
        builder.HasIndex(s => s.ReceivedAt).HasFilter("reviewed_at IS NULL AND (status = 'Waiting' OR cardinality(problems) > 0)");
        builder.HasOne<OfflineTill>().WithMany().HasForeignKey(s => s.TillId).OnDelete(DeleteBehavior.Restrict);
    }
}
