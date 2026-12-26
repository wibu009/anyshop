using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>A carrier paid out the cash it collected for the shop (rule 6.8). Rows are only ever added.</summary>
public sealed class DeliverySettlement
{
    private readonly List<SettledPayment> _payments = [];
    private readonly List<SettledRefund> _refunds = [];

    private DeliverySettlement()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>What the customers paid to the carrier, less what it paid back to them.</summary>
    public decimal Expected { get; private set; }

    /// <summary>What arrived at the shop. The difference is usually the carrier's fee.</summary>
    public decimal Received { get; private set; }
    public string? Note { get; private set; }

    /// <summary>The drawer that got the cash. Its entry there has the same ID. Empty if the money went to the bank account.</summary>
    public Guid? CashShiftId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<SettledPayment> Payments => _payments;
    public IReadOnlyCollection<SettledRefund> Refunds => _refunds;

    public static DeliverySettlement Create(
        Guid id, IReadOnlyCollection<Payment> payments, IReadOnlyCollection<Refund> refunds, decimal received, string? note, Actor actor, string fingerprint, DateTimeOffset now, Guid? cashShiftId = null)
    {
        var settlement = new DeliverySettlement
        {
            Id = id, Expected = payments.Sum(p => p.Amount) - refunds.Sum(r => r.Amount), Received = received, Note = note, Actor = actor, Fingerprint = fingerprint, CreatedAt = now, CashShiftId = cashShiftId,
        };
        settlement._payments.AddRange(payments.Select(p => new SettledPayment(p.Id)));
        settlement._refunds.AddRange(refunds.Select(r => new SettledRefund(r.Id)));
        return settlement;
    }
}

/// <summary>The payment is the key, so none can be settled twice.</summary>
public sealed class SettledPayment
{
    private SettledPayment()
    {
    }

    internal SettledPayment(Guid paymentId) => PaymentId = paymentId;

    public Guid PaymentId { get; private set; }
    public Guid SettlementId { get; private set; }
}

/// <summary>What a marketplace paid back to a customer, and took off from a payout. It counts once, like a payment.</summary>
public sealed class SettledRefund
{
    private SettledRefund()
    {
    }

    internal SettledRefund(Guid refundId) => RefundId = refundId;

    public Guid RefundId { get; private set; }
    public Guid SettlementId { get; private set; }
}
