using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Customers;

/// <summary>Somebody whom the shop knows by name. Most sales have no customer, and need none.</summary>
public sealed class Customer
{
    private Customer()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Phone { get; private set; } = null!;

    /// <summary>The last digits, as for online orders, so 0912… and +84 912… are the same person.</summary>
    public string PhoneKey { get; private set; } = null!;

    /// <summary>For the shop. The customer never sees it.</summary>
    public string? Note { get; private set; }

    /// <summary>How much this person may owe at most. Zero means paying at once.</summary>
    public decimal CreditLimit { get; private set; }

    /// <summary>Whose prices they pay (rule 2.18). Empty for the normal ones.</summary>
    public Guid? GroupId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The personal details are gone, and the orders stay (rule 10.2).</summary>
    public DateTimeOffset? RemovedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static Customer Create(Guid id, string name, string phone, string phoneKey, string? note, decimal creditLimit, Guid? groupId, Actor actor, DateTimeOffset now) =>
        new() { Id = id, Name = name, Phone = phone, PhoneKey = phoneKey, Note = note, CreditLimit = creditLimit, GroupId = groupId, Actor = actor, CreatedAt = now };

    public void Change(string name, string phone, string phoneKey, string? note, decimal creditLimit, Guid? groupId) =>
        (Name, Phone, PhoneKey, Note, CreditLimit, GroupId) = (name, phone, phoneKey, note, creditLimit, groupId);

    public void Remove(DateTimeOffset now) => (Name, Phone, PhoneKey, Note, CreditLimit, GroupId, RemovedAt) = ("Removed", "", "", null, 0, null, now);
}

/// <summary>Money for goods that a customer took earlier. It pays the oldest orders first. Never edited.</summary>
public sealed class CustomerPayment
{
    private CustomerPayment()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }

    /// <summary>Where the money came in.</summary>
    public Guid LocationId { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;

    public static CustomerPayment Create(Guid id, Guid customerId, Guid locationId, decimal amount, Actor actor, string fingerprint, DateTimeOffset now) =>
        new() { Id = id, CustomerId = customerId, LocationId = locationId, Amount = amount, Actor = actor, Fingerprint = fingerprint, CreatedAt = now };
}
