using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Storefront.Infrastructure.Wishes;

internal sealed class DesignWishConfiguration : IEntityTypeConfiguration<DesignWish>
{
    public void Configure(EntityTypeBuilder<DesignWish> builder)
    {
        builder.ToTable("design_wishes");
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.Text).HasMaxLength(2000);
        builder.Property(w => w.Page).HasMaxLength(100);
        builder.Ignore(w => w.EventKey);
        builder.Property(w => w.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(w => w.Answer).HasMaxLength(2000);
        builder.Property(w => w.DoneBy).HasMaxLength(100);
        builder.HasIndex(w => new { w.DraftId, w.CreatedAt });
        builder.HasActor(w => w.Actor);
    }
}
