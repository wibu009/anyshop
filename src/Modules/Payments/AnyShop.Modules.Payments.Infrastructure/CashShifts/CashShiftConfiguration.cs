using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Application;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure.CashShifts;

internal sealed class CashShiftConfiguration : IEntityTypeConfiguration<CashShift>
{
    public void Configure(EntityTypeBuilder<CashShift> builder)
    {
        builder.ToTable("cash_shifts");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Register).HasMaxLength(50);
        builder.Property(s => s.ClosingNote).HasMaxLength(500);
        builder.HasActor(s => s.OpenedBy, "opened_by");
        builder.HasActor(s => s.ClosedBy!, "closed_by");
        builder.HasIndex(s => s.OpenedAt);
        builder.HasIndex(s => new { s.LocationId, s.Register }).IsUnique().HasFilter("closed_at IS NULL")
            .HasDatabaseName(UniqueConstraints.OpenRegister);
    }
}
