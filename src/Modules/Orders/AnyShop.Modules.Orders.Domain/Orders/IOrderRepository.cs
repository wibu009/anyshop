namespace AnyShop.Modules.Orders.Domain.Orders;

public interface IOrderRepository
{
    Task<Order?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Locks the order until the transaction ends and loads it with its lines.</summary>
    Task<Order?> LockAsync(Guid id, CancellationToken ct);

    /// <summary>A readable, unique number. Numbers may have gaps (rule 5.8).</summary>
    Task<string> NextNumberAsync(CancellationToken ct);

    void Add(Order order);
}
