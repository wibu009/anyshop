namespace AnyShop.Modules.Payments.Domain.GiftCards;

public interface IGiftCardRepository
{
    Task<GiftCard?> FindAsync(Guid id, CancellationToken ct);
    Task<GiftCard?> FindByCodeAsync(string codeHash, CancellationToken ct);

    /// <summary>Nobody else changes the money on these cards until the transaction ends.</summary>
    Task LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    Task<decimal> GetBalanceAsync(Guid id, CancellationToken ct);
    void Add(GiftCard card);
    void Add(GiftCardMove move);
}
