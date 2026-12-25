using AnyShop.Common.Domain;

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
    /// <summary>IDs that are unknown are missing in the answer.</summary>
    Task<IReadOnlyDictionary<Guid, OrderName>> FindOrdersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>The orders whose goods came back. Both halves of an exchange have the same ID, so a return needs its own question.</summary>
    Task<IReadOnlyDictionary<Guid, OrderName>> FindReturnsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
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

/// <summary>The kinds of lines in each book. A form can choose some of them.</summary>
public static class BookKinds
{
    public const string CashAdded = "CashAdded";
    public const string CashRemoved = "CashRemoved";
    public const string CashDifference = "CashDifference";
    public const string CashFloat = "CashFloat";

    public static IReadOnlyDictionary<Book, IReadOnlyList<string>> All { get; } = new Dictionary<Book, IReadOnlyList<string>>
    {
        [Book.Sales] = ["Sale", "Delivery", "Return"],
        [Book.Purchases] = ["Receipt", "Return"],
        [Book.Expenses] = ["Rent", "Wages", "Utilities", "Transport", "Marketing", "Supplies", "Repairs", "Fees", "Taxes", "Other", "PriceDifference"],
        [Book.Money] = ["Payment", "Refund", CashAdded, CashRemoved, CashDifference, CashFloat, "Payout", "GiftCard", "Expense", "Transfer", "Supplier", "Owner"],
        [Book.Goods] = ["Receipt", "Sale", "Return", "WriteOff", "Count", "SupplierReturn"],
    };
}

/// <param name="Document">The number that people know, such as the one of an order.</param>
/// <param name="Kind">What kind of thing happened, such as <c>Sale</c>, <c>Return</c> or <c>Rent</c>.</param>
public sealed record BookLine(Book Book, DateTimeOffset At, string Document, string Kind, string Text)
{
    /// <summary>The order to look at.</summary>
    public Guid? OrderId { get; init; }

    /// <summary>An order whose number the books have to find.</summary>
    public Guid? SourceId { get; init; }

    /// <summary>The same for a return.</summary>
    public Guid? ReturnId { get; init; }

    /// <summary>The supplier or whoever got the money.</summary>
    public string? Partner { get; init; }

    /// <summary>Only for money: one of <see cref="MoneyAccounts"/>.</summary>
    public string? Account { get; init; }
    public Guid? VariantId { get; init; }
    public string? Product { get; init; }
    public string? Sku { get; init; }

    /// <summary>Without tax. Negative for what came back.</summary>
    public decimal Net { get; init; }
    public decimal TaxRate { get; init; }
    public decimal Tax { get; init; }

    /// <summary>Only for sales: what the goods cost the shop. Negative for what came back and can be sold again.</summary>
    public decimal Cost { get; init; }

    /// <summary>Money, or the value of goods.</summary>
    public decimal In { get; init; }
    public decimal Out { get; init; }
    /// <summary>What the quantities count.</summary>
    public UnitOfMeasure Unit { get; init; }
    public decimal QuantityIn { get; init; }
    public decimal QuantityOut { get; init; }
}

public static class MoneyAccounts
{
    public const string Cash = "Cash";
    public const string Bank = "Bank";

    /// <summary>What carriers collected and did not pay out yet.</summary>
    public const string Carrier = "Carrier";

    /// <summary>What went through a payment gateway and was not paid out yet, as far as somebody wrote it down.</summary>
    public const string Gateway = "Gateway";

    /// <summary>Cash of a till without a connection that belongs to no cash shift. It is in "Cash" as soon as somebody puts it into a drawer.</summary>
    public const string NoShift = "NoShift";

    /// <summary>What customers paid for gift cards and did not spend yet. It is below zero, because the shop owes it.</summary>
    public const string GiftCards = "GiftCards";

    public static IReadOnlyList<string> All { get; } = [Cash, Bank, Carrier, Gateway, NoShift, GiftCards];
}
