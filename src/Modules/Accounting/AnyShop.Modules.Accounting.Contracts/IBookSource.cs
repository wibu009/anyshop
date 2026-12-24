namespace AnyShop.Modules.Accounting.Contracts;

/// <summary>
/// A module that has something for the books implements it. It gives what happened, line by line, from its own ledgers, so
/// every number in the books leads back to a document.
/// </summary>
public interface IBookSource
{
    Task<IReadOnlyList<BookLine>> GetAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct);

    /// <summary>What was there before a moment: one line for each account of money and for each product in stock.</summary>
    Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct);
}

/// <summary>Lets the books name an order, although only one module knows it.</summary>
public interface IOrderNames
{
    /// <param name="ids">Of orders or of returns. Others are missing in the answer.</param>
    Task<IReadOnlyDictionary<Guid, OrderName>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}

public sealed record OrderName(Guid OrderId, string Number);

public enum Book
{
    /// <summary>What customers got and brought back.</summary>
    Sales,

    /// <summary>Goods that came in.</summary>
    Purchases,

    /// <summary>What the shop paid for other things than goods.</summary>
    Expenses,

    /// <summary>Money that came in and went out, by account.</summary>
    Money,

    /// <summary>Goods that came in and went out, at their cost.</summary>
    Goods,
}

/// <param name="Document">The number that people know, such as the one of an order.</param>
/// <param name="Kind">What kind of thing happened, such as <c>Sale</c>, <c>Return</c> or <c>Rent</c>.</param>
public sealed record BookLine(Book Book, DateTimeOffset At, string Document, string Kind, string Text)
{
    /// <summary>The order to look at.</summary>
    public Guid? OrderId { get; init; }

    /// <summary>An order or a return whose number the books have to find.</summary>
    public Guid? SourceId { get; init; }

    /// <summary>The supplier or whoever got the money.</summary>
    public string? Partner { get; init; }

    /// <summary>Only for money: Cash, Bank, Carrier or Gateway.</summary>
    public string? Account { get; init; }
    public Guid? VariantId { get; init; }
    public string? Product { get; init; }
    public string? Sku { get; init; }

    /// <summary>Without tax. Negative for what came back.</summary>
    public decimal Net { get; init; }
    public decimal TaxRate { get; init; }
    public decimal Tax { get; init; }

    /// <summary>Money, or the value of goods.</summary>
    public decimal In { get; init; }
    public decimal Out { get; init; }
    public decimal QuantityIn { get; init; }
    public decimal QuantityOut { get; init; }
}

public static class MoneyAccounts
{
    public const string Cash = "Cash";
    public const string Bank = "Bank";

    /// <summary>What carriers collected and did not pay out yet.</summary>
    public const string Carrier = "Carrier";

    /// <summary>What went through a payment gateway. The shop does not see when it pays out.</summary>
    public const string Gateway = "Gateway";
}
