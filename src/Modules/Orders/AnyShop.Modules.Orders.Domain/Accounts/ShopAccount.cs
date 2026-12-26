namespace AnyShop.Modules.Orders.Domain.Accounts;

/// <summary>A customer of the web shop who signs in (rule 10.12). It is somebody else than the staff, and has no password.</summary>
public sealed class ShopAccount
{
    private ShopAccount()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>In small letters. Whoever reads its messages is the owner of the account.</summary>
    public string Email { get; private set; } = null!;
    public string? Name { get; private set; }
    public string? Phone { get; private set; }

    /// <summary>The person whom the counter knows. Only somebody of the shop connects them, with the customer standing there.</summary>
    public Guid? CustomerId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<ShopAddress> Addresses { get; private set; } = [];

    public static ShopAccount Create(string email, DateTimeOffset now) => new() { Id = Guid.CreateVersion7(), Email = email, CreatedAt = now };

    public void Change(string? name, string? phone) => (Name, Phone) = (name, phone);

    public void Connect(Guid? customerId) => CustomerId = customerId;

    /// <summary>Adds an address, or changes the one with this ID.</summary>
    public void Save(ShopAddress address) => Addresses = [.. Addresses.Where(a => a.Id != address.Id), address];

    public void RemoveAddress(Guid id) => Addresses = [.. Addresses.Where(a => a.Id != id)];
}

/// <param name="Street">Without the ward and the province, if there are any.</param>
public sealed record ShopAddress(Guid Id, string Name, string Phone, string Street, string? Ward, string? Province);

/// <summary>A browser that is signed in.</summary>
public sealed class ShopAccountSession
{
    /// <summary>Nobody wants to look for a code before every purchase.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    private ShopAccountSession()
    {
    }

    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }

    /// <summary>The browser has the secret, and the shop only this.</summary>
    public string SecretHash { get; private set; } = null!;
    public DateTimeOffset EndsAt { get; private set; }

    public static ShopAccountSession Start(Guid accountId, string secretHash, DateTimeOffset now) => new() { Id = Guid.CreateVersion7(), AccountId = accountId, SecretHash = secretHash, EndsAt = now + Lifetime };
}

/// <summary>A product that somebody wants to remember.</summary>
public sealed class ShopWish
{
    private ShopWish()
    {
    }

    public Guid AccountId { get; private set; }
    public Guid ProductId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static ShopWish Create(Guid accountId, Guid productId, DateTimeOffset now) => new() { AccountId = accountId, ProductId = productId, CreatedAt = now };
}

public interface IShopAccountRepository
{
    /// <summary>Locked until the transaction ends.</summary>
    Task<ShopAccount?> LockAsync(Guid id, CancellationToken ct);
    Task<ShopAccount?> FindByEmailAsync(string email, CancellationToken ct);
    void Add(ShopAccount account);
    void Add(ShopAccountSession session);
    void Add(ShopWish wish);
    Task EndSessionAsync(string secretHash, CancellationToken ct);
    Task EndSessionsAsync(Guid accountId, CancellationToken ct);
    Task RemoveWishesAsync(Guid accountId, IReadOnlyCollection<Guid> productIds, CancellationToken ct);

    /// <summary>With its sessions, addresses and wishes. Its orders stay, and belong to nobody then.</summary>
    Task RemoveAsync(Guid id, CancellationToken ct);
}
