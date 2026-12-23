using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Returns;

namespace AnyShop.Modules.Orders.Domain.Orders;

public sealed class Order
{
    private readonly List<OrderLine> _lines = [];

    private Order()
    {
    }

    public Guid Id { get; private set; }
    public string Number { get; private set; } = null!;
    public OrderChannel Channel { get; private set; }
    public Guid LocationId { get; private set; }
    public OrderStatus Status { get; private set; }
    public PaymentStatus PaymentStatus { get; private set; }
    public FulfillmentStatus FulfillmentStatus { get; private set; }
    public string Currency { get; private set; } = null!;
    public decimal Total { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>
    /// A counter sale: the goods are handed over right away, and the caller records the payment in the same
    /// transaction (rule 5.2).
    /// </summary>
    public static Order SellAtCounter(
        Guid id, string number, Guid locationId, Currency currency, IEnumerable<OrderLine> lines, Actor actor,
        string fingerprint, DateTimeOffset now)
    {
        var order = new Order
        {
            Id = id, Number = number, Channel = OrderChannel.Counter, LocationId = locationId,
            Status = OrderStatus.Completed, PaymentStatus = PaymentStatus.Unpaid, FulfillmentStatus = FulfillmentStatus.Fulfilled,
            Currency = currency.Code, CreatedAt = now, Actor = actor, Fingerprint = fingerprint,
        };
        order._lines.AddRange(lines);
        order.Total = order._lines.Sum(l => l.LineTotal);
        return order;
    }

    /// <summary>The payment status follows from the money received and given back. Nobody sets it by hand (rule 5.1).</summary>
    public void UpdatePaymentStatus(decimal paid, decimal refunded) =>
        PaymentStatus =
            refunded > 0 ? (refunded >= paid ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded)
            : paid >= Total ? PaymentStatus.Paid
            : paid > 0 ? PaymentStatus.PartiallyPaid
            : PaymentStatus.Unpaid;

    /// <summary>
    /// Takes whole lines back in resellable condition. Nothing can come back twice (rule 7.1). Goods return to
    /// the location that sold them.
    /// </summary>
    /// <param name="alreadyReturned">Lines of this order that came back earlier. Lock the order before loading them.</param>
    public Result<Return> TakeBack(
        Guid returnId, IReadOnlyCollection<Guid> lineIds, IReadOnlyCollection<Guid> alreadyReturned, Actor actor,
        string fingerprint, DateTimeOffset now)
    {
        var lines = _lines.Where(l => lineIds.Contains(l.Id)).ToList();
        if (lines.Count != lineIds.Count)
        {
            return OrderErrors.LineNotFound;
        }

        return lines.FirstOrDefault(l => alreadyReturned.Contains(l.Id)) is { } again
            ? OrderErrors.AlreadyReturned(again.ProductName)
            : Return.Create(returnId, Id, LocationId, lines, actor, fingerprint, now);
    }
}
