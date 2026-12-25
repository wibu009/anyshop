using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Accounting.Contracts;

/// <summary>Where the money for a supplier comes from.</summary>
public enum PaymentSource
{
    Bank,
    Drawer,

    /// <summary>The owner paid it privately.</summary>
    Owner,
}

/// <summary>The drawers of the shop. The books move cash through them, so a shift always expects the right amount.</summary>
public interface IDrawers
{
    /// <summary>All open drawers of the locations where the current account works.</summary>
    Task<IReadOnlyList<OpenDrawer>> GetOpenAsync(CancellationToken ct);

    /// <summary>Whether the current account works where this drawer is.</summary>
    Task<bool> CanUseAsync(Guid cashShiftId, CancellationToken ct);

    /// <summary>Puts cash into an open drawer, or takes it out. Refused if the drawer is closed or does not hold that much.</summary>
    /// <param name="id">The ID of what caused it, so the entry in the drawer has the same one.</param>
    /// <param name="amount">Negative to take cash out.</param>
    Task<Result> MoveAsync(Guid id, Guid cashShiftId, decimal amount, string reason, CancellationToken ct);
}

/// <param name="Expected">What it should hold now.</param>
public sealed record OpenDrawer(Guid Id, Guid LocationId, string Register, decimal Expected);

/// <summary>Payments to suppliers, for the module that knows what the shop bought from them.</summary>
public interface ISupplierPayments
{
    /// <summary>Pays for goods in the moment when they arrive.</summary>
    /// <param name="id">The ID of the goods receipt.</param>
    Task<Result> PayAsync(Guid id, Guid? supplierId, string? supplier, decimal amount, PaymentSource source, Guid? cashShiftId, string? document, CancellationToken ct);

    /// <summary>What was paid to each supplier, minus what came back.</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> GetPaidAsync(CancellationToken ct);
    Task<IReadOnlyList<SupplierPayment>> GetAsync(Guid supplierId, CancellationToken ct);
}

/// <param name="Amount">Negative if money came back.</param>
/// <param name="CanReverse">It is neither reversed nor reverses another one.</param>
public sealed record SupplierPayment(Guid Id, DateOnly Day, decimal Amount, string PaidFrom, string? Text, string? Document, DateTimeOffset CreatedAt, bool CanReverse);

/// <summary>Lets the books name a supplier, although only one module knows them.</summary>
public interface ISupplierNames
{
    Task<string?> FindAsync(Guid supplierId, CancellationToken ct);
}

/// <summary>Money that nobody has paid yet. It is on no account, but a shop has to know it.</summary>
public interface IOpenDebts
{
    Task<OpenDebt> GetAsync(CancellationToken ct);
}

/// <param name="Kind">CustomersOwe, ShopOwesSuppliers or ShopOwesGiftCards.</param>
public sealed record OpenDebt(string Kind, decimal Amount);
