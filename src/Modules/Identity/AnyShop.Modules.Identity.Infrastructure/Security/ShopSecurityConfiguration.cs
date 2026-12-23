using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

internal sealed class ShopSecurityConfiguration : IEntityTypeConfiguration<ShopSecurity>
{
    public void Configure(EntityTypeBuilder<ShopSecurity> builder)
    {
        builder.ToTable("shop_security", t => t.HasCheckConstraint("ck_shop_security_one_row", $"id = {ShopSecurity.OnlyId}"));
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.NotificationEmail).HasMaxLength(254);
    }
}
