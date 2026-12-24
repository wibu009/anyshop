using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Storefront.Infrastructure.Wishes;

internal sealed class WishStepConfiguration : IEntityTypeConfiguration<WishStep>
{
    public void Configure(EntityTypeBuilder<WishStep> builder)
    {
        builder.ToTable("design_wish_steps");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Text).HasMaxLength(WishStep.MostText);
        builder.HasOne<DesignWish>().WithMany().HasForeignKey(s => s.WishId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.WishId, s.At });
        builder.HasIndex(s => new { s.BegunBy, s.At }).HasFilter("begun_by IS NOT NULL");
    }
}
