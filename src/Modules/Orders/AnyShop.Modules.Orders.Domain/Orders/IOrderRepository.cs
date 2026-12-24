namespace AnyShop.Modules.Orders.Domain.Orders;

public interface IOrderRepository
{
    Task<Order?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Locks the order until the transaction ends and loads it with its lines.</summary>
    Task<Order?> LockAsync(Guid id, CancellationToken ct);

    /// <param name="prefix">Shows where the order comes from, such as C for the counter and W for the web shop.</param>
    /// <summary>A readable, unique number. Numbers may have gaps (rule 5.8).</summary>
    Task<string> NextNumberAsync(string prefix, CancellationToken ct);

    /// <summary>A till that forgot what it sold before can use a number twice.</summary>
    Task<bool> IsNumberTakenAsync(string number, CancellationToken ct);
    void Add(Order order);
}
