using AnyShop.Modules.Storefront.Domain.Designer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

internal sealed class DesignerAccountConfiguration : IEntityTypeConfiguration<DesignerAccount>
{
    public void Configure(EntityTypeBuilder<DesignerAccount> builder)
    {
        builder.ToTable("designer_accounts");
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Name).HasMaxLength(60);
        builder.Property(d => d.Style).HasMaxLength(500);
        builder.Property(d => d.Provider).HasMaxLength(20);
        builder.Property(d => d.Address).HasMaxLength(200);
        builder.Property(d => d.Model).HasMaxLength(100);
        builder.Property(d => d.KeyBox).HasMaxLength(2000);
    }
}
