using AnyShop.Common.Domain;

namespace AnyShop.Modules.Accounting.Contracts;

/// <summary>Whoever sells tells what happened, in the same transaction. What follows from it is the work of the invoices (rule 10.11).</summary>
public interface IInvoices
{
    /// <summary>A customer has the goods now.</summary>
    void Sold(Guid orderId);

    /// <summary>Goods that somebody bought came back.</summary>
    void CameBack(Guid returnId);

    /// <summary>Whether an invoice with the details of a person still waits for the provider or for a repair.</summary>
    Task<bool> NeedsBuyerAsync(Guid orderId, CancellationToken ct);
}

/// <summary>What was sold, for the module that writes invoices.</summary>
public interface ISoldGoods
{
    /// <returns>What the customer has now, without what came back. Null for an order that nobody knows.</returns>
    Task<SoldOrder?> FindOrderAsync(Guid orderId, CancellationToken ct);

    /// <summary>Only what came back in this return.</summary>
    Task<SoldOrder?> FindReturnAsync(Guid returnId, CancellationToken ct);
}

/// <param name="HandedOverAt">Null as long as the customer does not have the goods.</param>
/// <param name="ReturnIds">The returns that are taken off the lines already.</param>
public sealed record SoldOrder(Guid OrderId, string Number, Guid LocationId, DateTimeOffset? HandedOverAt, IReadOnlyList<SoldLine> Lines, IReadOnlyList<Guid> ReturnIds);

/// <param name="Sku">Null for the delivery.</param>
/// <param name="Net">Without tax, after all discounts.</param>
public sealed record SoldLine(string Name, string? Sku, decimal Quantity, decimal Net, decimal TaxRate, decimal Tax, UnitOfMeasure Unit = UnitOfMeasure.Piece);
