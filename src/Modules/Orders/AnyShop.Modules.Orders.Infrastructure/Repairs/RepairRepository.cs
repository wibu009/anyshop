using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Repairs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Repairs;

internal sealed class RepairRepository(AnyShopDbContext db) : IRepairRepository
{
    public async Task<Repair?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<Repair>([id], ct);
        return await db.Set<Repair>().Include(r => r.Steps).Include(r => r.Parts).AsSplitQuery().SingleOrDefaultAsync(r => r.Id == id, ct);
    }

    public Task<bool> IsStepTakenAsync(Guid stepId, Guid exceptRepairId, CancellationToken ct) => db.Set<RepairStep>().AnyAsync(s => s.Id == stepId && s.RepairId != exceptRepairId, ct);

    public async Task<IReadOnlyDictionary<Guid, int>> CountOpenAsync(IReadOnlyCollection<Guid> orderLineIds, CancellationToken ct) =>
        await db.Set<Repair>().Where(r => r.ClosedAt == null && r.OrderLineId != null && orderLineIds.Contains(r.OrderLineId.Value)).GroupBy(r => r.OrderLineId!.Value)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);

    public void Add(Repair repair) => db.Add(repair);
}

internal sealed class RepairConfigurations : IEntityTypeConfiguration<Repair>, IEntityTypeConfiguration<RepairStep>, IEntityTypeConfiguration<RepairPart>
{
    public void Configure(EntityTypeBuilder<Repair> builder)
    {
        builder.ToTable("repairs");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Number).HasMaxLength(20);
        builder.HasIndex(r => r.Number).IsUnique();
        builder.Property(r => r.CustomerName).HasMaxLength(100);
        builder.Property(r => r.Phone).HasMaxLength(20);
        builder.Property(r => r.PhoneKey).HasMaxLength(20);
        builder.HasIndex(r => r.PhoneKey);
        builder.Property(r => r.Item).HasMaxLength(200);
        builder.Property(r => r.Serial).HasMaxLength(64);
        builder.Property(r => r.Fault).HasMaxLength(1000);
        builder.Property(r => r.Accessories).HasMaxLength(500);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.TrackingHash).HasMaxLength(64);
        builder.HasIndex(r => r.TrackingHash).IsUnique();
        builder.Property(r => r.Fingerprint).HasMaxLength(64);
        builder.HasIndex(r => r.LocationId).HasDatabaseName("ix_repairs_open").HasFilter("closed_at IS NULL");
        builder.HasIndex(r => r.CreatedAt);
        builder.HasActor(r => r.Actor);
        builder.HasOne<Customer>().WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrderLine>().WithMany().HasForeignKey(r => r.OrderLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(r => r.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Steps).WithOne().HasForeignKey(s => s.RepairId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Parts).WithOne().HasForeignKey(p => p.RepairId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<RepairStep> builder)
    {
        builder.ToTable("repair_steps");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Note).HasMaxLength(500);
        builder.HasActor(s => s.Actor);
    }

    public void Configure(EntityTypeBuilder<RepairPart> builder)
    {
        builder.ToTable("repair_parts");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(300);
        builder.Property(p => p.Serial).HasMaxLength(64);
        builder.Property(p => p.Unit).HasConversion<string>().HasMaxLength(20);
    }
}
