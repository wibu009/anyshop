namespace AnyShop.Modules.Orders.Domain.Customers;

/// <summary>Customers with prices of their own, such as resellers (rule 2.18).</summary>
public sealed class CustomerGroup
{
    private CustomerGroup()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>What they pay less for everything that has no price of its own for them.</summary>
    public decimal Percent { get; private set; }

    public static CustomerGroup Create(Guid id, string name, decimal percent) => new() { Id = id, Name = name, Percent = percent };

    public void Change(string name, decimal percent) => (Name, Percent) = (name, percent);
}

public interface ICustomerGroupRepository
{
    Task<CustomerGroup?> FindAsync(Guid id, CancellationToken ct);
    void Add(CustomerGroup group);

    /// <summary>Its customers have none then, and its prices go away with it.</summary>
    void Remove(CustomerGroup group);
}
