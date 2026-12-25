using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>Money received for an order. Rows are only ever added.</summary>
public sealed class Payment
{
    private Payment()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }

    /// <summary>What the customer handed over, before change. Only for the receipt.</summary>
    public decimal? CashReceived { get; private set; }

    /// <summary>The drawer that got the cash. For a transfer at the counter, the shift in which it came, so whoever closes it can compare it with the bank.</summary>
    public Guid? CashShiftId { get; private set; }

    /// <summary>
    /// Only for a sale without a connection: the drawer that got the cash was counted before the sale arrived, so the
    /// difference of that shift contains it (rule 8.6).
    /// </summary>
    public Guid? CountedInShiftId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static Payment Cash(
        Guid orderId, decimal amount, decimal? cashReceived, Guid? cashShiftId, Actor actor, DateTimeOffset now, Guid? countedInShiftId = null) =>
        new()
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, Method = PaymentMethod.Cash, Amount = amount, CashReceived = cashReceived,
            CashShiftId = cashShiftId, CountedInShiftId = countedInShiftId, Actor = actor, CreatedAt = now,
        };

    /// <param name="id">Chosen by the client, so nobody records one transfer twice.</param>
    public static Payment Transfer(Guid id, Guid orderId, decimal amount, Actor actor, DateTimeOffset now, Guid? cashShiftId = null) =>
        new()
        {
            Id = id, OrderId = orderId, Method = PaymentMethod.BankTransfer, Amount = amount, CashShiftId = cashShiftId, Actor = actor, CreatedAt = now,
        };

    public static Payment CashOnDelivery(Guid orderId, decimal amount, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, Method = PaymentMethod.CashOnDelivery, Amount = amount, Actor = actor, CreatedAt = now,
        };

    /// <param name="id">The ID of the try, so the same money is never recorded twice.</param>
    public static Payment Gateway(Guid id, Guid orderId, decimal amount, DateTimeOffset now) =>
        new()
        {
            Id = id, OrderId = orderId, Method = PaymentMethod.Gateway, Amount = amount, Actor = Actor.Customer, CreatedAt = now,
        };

    public static Payment GiftCard(Guid orderId, decimal amount, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, Method = PaymentMethod.GiftCard, Amount = amount, Actor = actor, CreatedAt = now,
        };

    public static Payment Exchange(Guid orderId, decimal amount, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, Method = PaymentMethod.Exchange, Amount = amount, Actor = actor, CreatedAt = now,
        };
}
