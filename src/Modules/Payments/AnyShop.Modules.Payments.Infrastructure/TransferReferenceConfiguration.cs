using AnyShop.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class TransferReferenceConfiguration : IEntityTypeConfiguration<TransferReference>
{
    public void Configure(EntityTypeBuilder<TransferReference> builder)
    {
        builder.ToTable("transfer_references");
        builder.HasKey(r => r.PaymentId);
        builder.Property(r => r.PaymentId).ValueGeneratedNever();
        builder.Property(r => r.Text).HasMaxLength(200);
        builder.HasOne<Payment>().WithOne().HasForeignKey<TransferReference>(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}
