using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Method).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => r.OrderId);
        builder.HasOne<CashShift>().WithMany().HasForeignKey(r => r.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(r => r.Actor);
    }
}
