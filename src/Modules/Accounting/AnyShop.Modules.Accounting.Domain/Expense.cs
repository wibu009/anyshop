using AnyShop.Common.Domain;

namespace AnyShop.Modules.Accounting.Domain;

public enum ExpenseKind
{
    Rent,
    Wages,
    Utilities,
    Transport,
    Marketing,
    Supplies,
    Repairs,
    Fees,

    /// <summary>Taxes and dues that are a cost, such as one for the shop sign.</summary>
    Taxes,

    /// <summary>Income tax and value added tax. They leave the bank, but they are no cost.</summary>
    PaidTaxes,
    Other,
}

public enum PaidFrom
{
    Bank,

    /// <summary>The cash shift has the removal of the cash, so the books of money take it from there.</summary>
    Drawer,

    /// <summary>The owner paid it privately.</summary>
    Owner,
}

/// <summary>What the shop paid for other things than goods. Never edited or deleted: a mistake is reversed by another one.</summary>
public sealed class Expense
{
    private Expense()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The day on the document. It can be earlier than the day on which somebody wrote it down.</summary>
    public DateOnly Day { get; private set; }
    public ExpenseKind Kind { get; private set; }
    public string Text { get; private set; } = null!;
    public string? Partner { get; private set; }

    /// <summary>The number on the invoice or receipt.</summary>
    public string? Document { get; private set; }

    /// <summary>With tax. Negative if it reverses another one.</summary>
    public decimal Total { get; private set; }
    public decimal TaxRate { get; private set; }

    /// <summary>A part of the total.</summary>
    public decimal Tax { get; private set; }
    public PaidFrom PaidFrom { get; private set; }

    /// <summary>The drawer that paid it. Its entry there has the same ID. Empty if somebody took the cash out by hand.</summary>
    public Guid? CashShiftId { get; private set; }
    public Guid? ReversesId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;

    public static Expense Create(
        Guid id, DateOnly day, ExpenseKind kind, string text, string? partner, string? document, decimal total, decimal taxRate, PaidFrom paidFrom, Currency currency, Actor actor,
        string fingerprint, DateTimeOffset now, Guid? cashShiftId = null) => new()
        {
            CashShiftId = cashShiftId, Id = id, Day = day, Kind = kind, Text = text, Partner = partner, Document = document, Total = total, TaxRate = taxRate,
            Tax = currency.Round(total * taxRate / (100 + taxRate)), PaidFrom = paidFrom, Actor = actor, Fingerprint = fingerprint, CreatedAt = now,
        };

    /// <summary>The opposite of this expense.</summary>
    /// <param name="day">Its own day if the books of that day are still open.</param>
    public Expense Reverse(Guid id, DateOnly day, string reason, Actor actor, string fingerprint, DateTimeOffset now, Guid? cashShiftId = null) => new()
    {
        CashShiftId = cashShiftId, Id = id, Day = day, Kind = Kind, Text = reason, Partner = Partner, Document = Document, Total = -Total, TaxRate = TaxRate, Tax = -Tax, PaidFrom = PaidFrom,
        ReversesId = Id, Actor = actor, Fingerprint = fingerprint, CreatedAt = now,
    };
}
