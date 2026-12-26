namespace AnyShop.Modules.Orders.Domain.Repairs;

public interface IRepairRepository
{
    Task<Repair?> LockAsync(Guid id, CancellationToken ct);
    void Add(Repair repair);
}
