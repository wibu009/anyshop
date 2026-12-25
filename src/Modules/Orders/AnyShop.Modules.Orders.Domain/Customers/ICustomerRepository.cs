namespace AnyShop.Modules.Orders.Domain.Customers;

public interface ICustomerRepository
{
    /// <summary>
    /// Locks a customer until the transaction ends, so two sales at the same moment cannot both use the rest of the limit. Lock
    /// the customer before orders and products, never after them.
    /// </summary>
    /// <returns>Nothing for somebody whose details were removed.</returns>
    Task<Customer?> LockAsync(Guid id, CancellationToken ct);
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);

    /// <summary>What this person still has to pay, at all locations.</summary>
    Task<decimal> GetDueAsync(Guid customerId, CancellationToken ct);

    /// <summary>The orders that are not paid yet, the oldest first.</summary>
    Task<IReadOnlyList<Guid>> GetUnpaidOrdersAsync(Guid customerId, CancellationToken ct);

    /// <summary>Everything this person bought at the counter, and in the web shop with the same phone number.</summary>
    Task<IReadOnlyList<Guid>> GetOrdersAsync(Customer customer, CancellationToken ct);
    Task<CustomerPayment?> FindPaymentAsync(Guid id, CancellationToken ct);
    void Add(Customer customer);
    void Add(CustomerPayment payment);
    void Add(PointMove move);

    /// <summary>What people typed about this customer. The points stay (rule 10.7).</summary>
    Task ForgetReasonsAsync(Guid customerId, CancellationToken ct);
}
