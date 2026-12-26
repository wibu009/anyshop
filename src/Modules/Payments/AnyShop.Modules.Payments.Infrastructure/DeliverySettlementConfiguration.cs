using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure;

internal sealed class DeliverySettlementConfiguration : IEntityTypeConfiguration<DeliverySettlement>, IEntityTypeConfiguration<SettledPayment>, IEntityTypeConfiguration<SettledRefund>
{
    public void Configure(EntityTypeBuilder<DeliverySettlement> builder)
    {
        builder.ToTable("delivery_settlements");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Note).HasMaxLength(200);
        builder.Property(s => s.Fingerprint).HasMaxLength(64);
        builder.HasOne<CashShift>().WithMany().HasForeignKey(s => s.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(s => s.Actor);
        builder.HasMany(s => s.Refunds).WithOne().HasForeignKey(r => r.SettlementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Payments).WithOne().HasForeignKey(p => p.SettlementId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<SettledPayment> builder)
    {
        builder.ToTable("delivery_settlement_payments");
        builder.HasKey(p => p.PaymentId);
        builder.Property(p => p.PaymentId).ValueGeneratedNever();
        builder.HasOne<Payment>().WithOne().HasForeignKey<SettledPayment>(p => p.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<SettledRefund> builder)
    {
        builder.ToTable("delivery_settlement_refunds");
        builder.HasKey(r => r.RefundId);
        builder.Property(r => r.RefundId).ValueGeneratedNever();
        builder.HasOne<Refund>().WithOne().HasForeignKey<SettledRefund>(r => r.RefundId).OnDelete(DeleteBehavior.Restrict);
    }
}
