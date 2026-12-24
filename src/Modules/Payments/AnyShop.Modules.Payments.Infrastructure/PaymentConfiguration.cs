using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(p => p.OrderId);
        builder.HasOne<CashShift>().WithMany().HasForeignKey(p => p.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CashShift>().WithMany().HasForeignKey(p => p.CountedInShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(p => p.Actor);
    }
}
