using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Tabs;

internal sealed class TabConfigurations : IEntityTypeConfiguration<Tab>, IEntityTypeConfiguration<TabRound>, IEntityTypeConfiguration<TabLine>, IEntityTypeConfiguration<TabRemoval>
{
    public void Configure(EntityTypeBuilder<Tab> builder)
    {
        builder.ToTable("tabs");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(40);
        builder.Property(t => t.NameKey).HasMaxLength(80);
        builder.HasIndex(t => new { t.LocationId, t.NameKey }).IsUnique().HasFilter("closed_at IS NULL");
        builder.HasMany(t => t.Removals).WithOne().HasForeignKey(r => r.TabId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(t => t.Rounds).WithOne().HasForeignKey(r => r.TabId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(t => t.Lines).WithOne().HasForeignKey(l => l.TabId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<TabRound> builder)
    {
        builder.ToTable("tab_rounds");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Fingerprint).HasMaxLength(64);
        // The list of what to make asks every few seconds.
        builder.HasIndex(r => r.CreatedAt);
        builder.HasActor(r => r.Actor);
        builder.HasMany<TabLine>().WithOne().HasForeignKey(l => l.RoundId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<TabLine> builder)
    {
        builder.ToTable("tab_lines");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.ProductName).HasMaxLength(200);
        builder.Property(l => l.Sku).HasMaxLength(64);
        builder.Property(l => l.Note).HasMaxLength(200);
        builder.Property(l => l.Unit).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.Extras).HasJsonColumn();
        builder.Property(l => l.Parts).HasJsonColumn();
        builder.Ignore(l => l.Open);
    }

    public void Configure(EntityTypeBuilder<TabRemoval> builder)
    {
        builder.ToTable("tab_removals");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasOne<TabLine>().WithMany().HasForeignKey(r => r.LineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(r => r.Actor);
        builder.HasIndex(r => r.CreatedAt);
    }
}
