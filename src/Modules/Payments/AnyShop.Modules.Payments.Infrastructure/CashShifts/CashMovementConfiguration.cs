using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure.CashShifts;

internal sealed class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> builder)
    {
        builder.ToTable("cash_movements");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Reason).HasMaxLength(200);
        builder.Property(m => m.Fingerprint).HasMaxLength(64);
        builder.HasOne<CashShift>().WithMany().HasForeignKey(m => m.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(m => m.Actor);
    }
}
