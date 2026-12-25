using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Payments.Infrastructure.GiftCards;

internal sealed class GiftCardRepository(AnyShopDbContext db) : IGiftCardRepository
{
    public Task<GiftCard?> FindAsync(Guid id, CancellationToken ct) => db.Set<GiftCard>().SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<GiftCard?> FindByCodeAsync(string codeHash, CancellationToken ct) => db.Set<GiftCard>().SingleOrDefaultAsync(c => c.CodeHash == codeHash, ct);

    public Task LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => db.LockRowsAsync<GiftCard>(ids, ct);

    public Task<decimal> GetBalanceAsync(Guid id, CancellationToken ct) => db.Set<GiftCardMove>().Where(m => m.GiftCardId == id).SumAsync(m => m.Amount, ct);

    public void Add(GiftCard card) => db.Add(card);

    public void Add(GiftCardMove move) => db.Add(move);
}

internal sealed class GiftCardConfigurations : IEntityTypeConfiguration<GiftCard>, IEntityTypeConfiguration<GiftCardMove>
{
    public void Configure(EntityTypeBuilder<GiftCard> builder)
    {
        builder.ToTable("gift_cards");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.CodeHash).HasMaxLength(64);
        builder.HasIndex(c => c.CodeHash).IsUnique();
        builder.Property(c => c.LastFour).HasMaxLength(4);
        builder.HasIndex(c => c.LastFour);
        builder.Property(c => c.Fingerprint).HasMaxLength(64);
        builder.HasActor(c => c.Actor);
    }

    public void Configure(EntityTypeBuilder<GiftCardMove> builder)
    {
        builder.ToTable("gift_card_moves");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Reference).HasMaxLength(50);
        builder.HasOne<GiftCard>().WithMany().HasForeignKey(m => m.GiftCardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CashShift>().WithMany().HasForeignKey(m => m.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => m.OrderId);
        builder.HasIndex(m => m.CreatedAt);
        builder.HasActor(m => m.Actor);
    }
}
