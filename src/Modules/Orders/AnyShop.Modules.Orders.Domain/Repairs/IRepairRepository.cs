namespace AnyShop.Modules.Orders.Domain.Repairs;

public interface IRepairRepository
{
    Task<Repair?> LockAsync(Guid id, CancellationToken ct);
    /// <summary>A step of another repair has this ID.</summary>
    Task<bool> IsStepTakenAsync(Guid stepId, Guid exceptRepairId, CancellationToken ct);

    /// <summary>How many pieces of these lines of an order are here for a repair.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountOpenAsync(IReadOnlyCollection<Guid> orderLineIds, CancellationToken ct);
    void Add(Repair repair);
}
