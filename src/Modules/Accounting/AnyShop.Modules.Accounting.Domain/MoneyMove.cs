using AnyShop.Common.Domain;

namespace AnyShop.Modules.Accounting.Domain;

public enum MoneyMoveKind
{
    CashToBank,
    BankToCash,

    /// <summary>A payment gateway paid out what customers paid, minus its fee.</summary>
    GatewayPayout,
    SupplierPayment,

    /// <summary>A supplier paid money back.</summary>
    SupplierRefund,

    /// <summary>Money that is no revenue came to the bank account: from the owner, a loan, or what was there before AnyShop.</summary>
    MoneyIn,

    /// <summary>Money that is no cost left the bank account, for example to the owner.</summary>
    MoneyOut,
}

/// <summary>
/// Money that went from one account to another, or to a supplier. It is neither revenue nor a cost, but without it, the bank
/// book would not fit the statement of the bank. Never edited or deleted: a mistake is reversed by another one.
/// </summary>
public sealed class MoneyMove
{
    private MoneyMove()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The day in the statement of the bank. For cash, the day on which it left or reached the drawer.</summary>
    public DateOnly Day { get; private set; }
    public MoneyMoveKind Kind { get; private set; }

    /// <summary>With the fee. Negative if it reverses another one.</summary>
    public decimal Amount { get; private set; }

    /// <summary>What the gateway kept.</summary>
    public decimal Fee { get; private set; }

    /// <summary>Only for suppliers.</summary>
    public PaidFrom? PaidFrom { get; private set; }
    public Guid? SupplierId { get; private set; }
    public string? Partner { get; private set; }

    /// <summary>The drawer that the cash came from or went to. Its entry there has the same ID.</summary>
    public Guid? CashShiftId { get; private set; }
    public string? Text { get; private set; }
    public string? Document { get; private set; }
    public Guid? ReversesId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;

    public static MoneyMove Create(
        Guid id, DateOnly day, MoneyMoveKind kind, decimal amount, decimal fee, PaidFrom? paidFrom, Guid? supplierId, string? partner, Guid? cashShiftId, string? text, string? document,
        Actor actor, string fingerprint, DateTimeOffset now) => new()
        {
            Id = id, Day = day, Kind = kind, Amount = amount, Fee = fee, PaidFrom = paidFrom, SupplierId = supplierId, Partner = partner, CashShiftId = cashShiftId, Text = text,
            Document = document, Actor = actor, Fingerprint = fingerprint, CreatedAt = now,
        };

    public MoneyMove Reverse(Guid id, DateOnly day, Guid? cashShiftId, string reason, Actor actor, string fingerprint, DateTimeOffset now) => new()
    {
        Id = id, Day = day, Kind = Kind, Amount = -Amount, Fee = -Fee, PaidFrom = PaidFrom, SupplierId = SupplierId, Partner = Partner, CashShiftId = cashShiftId, Text = reason,
        Document = Document, ReversesId = Id, Actor = actor, Fingerprint = fingerprint, CreatedAt = now,
    };

    /// <summary>What it does to the drawer. Positive if cash goes in.</summary>
    public decimal CashIn => CashShiftId is null ? 0 : Kind is MoneyMoveKind.BankToCash or MoneyMoveKind.SupplierRefund ? Amount : -Amount;

    /// <summary>What it does to the bank account.</summary>
    public decimal BankIn => Kind switch
    {
        MoneyMoveKind.CashToBank or MoneyMoveKind.MoneyIn => Amount,
        MoneyMoveKind.GatewayPayout => Amount - Fee,
        MoneyMoveKind.BankToCash or MoneyMoveKind.MoneyOut => -Amount,
        MoneyMoveKind.SupplierPayment => PaidFrom == Domain.PaidFrom.Bank ? -Amount : 0,
        _ => PaidFrom == Domain.PaidFrom.Bank ? Amount : 0,
    };
}
