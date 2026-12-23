using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Storefront.Infrastructure.Media;

internal sealed class MediaFileConfiguration : IEntityTypeConfiguration<MediaFile>, IEntityTypeConfiguration<MediaContent>
{
    public void Configure(EntityTypeBuilder<MediaFile> builder)
    {
        builder.ToTable("media_files");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Description).HasMaxLength(200);
        builder.Property(m => m.ContentType).HasMaxLength(50);
        builder.Property(m => m.Hash).HasMaxLength(64);
        builder.HasIndex(m => m.Hash).IsUnique();
        builder.HasActor(m => m.Actor);
        builder.HasOne(m => m.Content).WithOne().HasForeignKey<MediaContent>(c => c.Id).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<MediaContent> builder)
    {
        builder.ToTable("media_contents");
        builder.Property(c => c.Id).ValueGeneratedNever();
    }
}
