using System.Text.Json;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Accounting.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Accounting.Infrastructure;

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expenses");
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.PaidFrom).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Text).HasMaxLength(200);
        builder.Property(e => e.Partner).HasMaxLength(200);
        builder.Property(e => e.Document).HasMaxLength(60);
        builder.Property(e => e.TaxRate).HasPrecision(5, 2);
        builder.Property(e => e.Fingerprint).HasMaxLength(64);
        builder.HasIndex(e => e.Day);
        builder.HasIndex(e => e.ReversesId).IsUnique();
        builder.HasOne<Expense>().WithOne().HasForeignKey<Expense>(e => e.ReversesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(e => e.Actor);
    }
}

internal sealed class MoneyMoveConfiguration : IEntityTypeConfiguration<MoneyMove>
{
    public void Configure(EntityTypeBuilder<MoneyMove> builder)
    {
        builder.ToTable("money_moves");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.PaidFrom).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Partner).HasMaxLength(200);
        builder.Property(m => m.Text).HasMaxLength(200);
        builder.Property(m => m.Document).HasMaxLength(100);
        builder.Property(m => m.Fingerprint).HasMaxLength(64);
        builder.Ignore(m => m.CashIn);
        builder.Ignore(m => m.BankIn);
        builder.HasIndex(m => m.Day);
        builder.HasIndex(m => m.SupplierId);
        builder.HasIndex(m => m.ReversesId).IsUnique();
        builder.HasOne<MoneyMove>().WithOne().HasForeignKey<MoneyMove>(m => m.ReversesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasActor(m => m.Actor);
    }
}

internal sealed class ClosedPeriodConfiguration : IEntityTypeConfiguration<ClosedPeriod>
{
    public void Configure(EntityTypeBuilder<ClosedPeriod> builder)
    {
        builder.ToTable("closed_periods");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.OpenedWhy).HasMaxLength(200);
        builder.Property(p => p.Totals).HasColumnType("jsonb").HasConversion(
            totals => JsonSerializer.Serialize(totals, JsonSerializerOptions.Web), json => JsonSerializer.Deserialize<Dictionary<string, decimal>>(json, JsonSerializerOptions.Web)!,
            // They never change after closing.
            new ValueComparer<Dictionary<string, decimal>>((a, b) => ReferenceEquals(a, b), t => t.Count, t => t));
        builder.HasActor(p => p.ClosedBy, "closed_by");
        builder.HasActor(p => p.OpenedBy!, "opened_by");
    }
}
