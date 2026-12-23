using System.Collections.ObjectModel;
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
    public bool PricesIncludeTax { get; private set; }
    public string? DiscountReason { get; private set; }
    public DateTimeOffset? ReturnableUntil { get; private set; }

    /// <summary>The goods that came back in the same exchange (rule 7.4).</summary>
    public Guid? ExchangeReturnId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>
    /// A counter sale: the goods are handed over right away, and the caller records the payment in the same
    /// transaction (rule 5.2).
    /// </summary>
    public static Order SellAtCounter(
        Guid id, string number, Guid locationId, Currency currency, IEnumerable<OrderLine> lines, SaleTerms terms, string? discountReason,
        Guid? exchangeReturnId, Actor actor, string fingerprint, DateTimeOffset now)
    {
        var order = new Order
        {
            Id = id, Number = number, Channel = OrderChannel.Counter, LocationId = locationId,
            Status = OrderStatus.Completed, PaymentStatus = PaymentStatus.Unpaid, FulfillmentStatus = FulfillmentStatus.Fulfilled,
            Currency = currency.Code, PricesIncludeTax = terms.PricesIncludeTax, ReturnableUntil = terms.ReturnableUntil,
            DiscountReason = discountReason, ExchangeReturnId = exchangeReturnId, CreatedAt = now, Actor = actor, Fingerprint = fingerprint,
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
    /// Takes goods back. Never more than was sold (rule 7.1). Goods return to the location that sold them.
    /// </summary>
    /// <param name="alreadyReturned">The quantity of each line that came back earlier. Lock the order before loading it.</param>
    /// <param name="allowLate">The shop makes an exception for goods that come back too late.</param>
    public Result<Return> TakeBack(
        Guid returnId, IReadOnlyList<ReturnedItem> items, IReadOnlyDictionary<Guid, decimal> alreadyReturned, bool allowLate,
        Currency currency, Actor actor, string fingerprint, DateTimeOffset now)
    {
        if (!allowLate && now > ReturnableUntil)
        {
            return OrderErrors.TooLate(ReturnableUntil.Value);
        }

        var returned = new Dictionary<Guid, decimal>(alreadyReturned);
        var lines = new List<ReturnLine>();
        foreach (var item in items)
        {
            if (_lines.SingleOrDefault(l => l.Id == item.OrderLineId) is not { } line)
            {
                return OrderErrors.LineNotFound;
            }

            var before = returned.GetValueOrDefault(line.Id);
            var after = before + item.Quantity;
            if (after > line.Quantity)
            {
                return before == line.Quantity
                    ? OrderErrors.AlreadyReturned(line.ProductName)
                    : OrderErrors.ReturnTooLarge(line.ProductName, line.Quantity - before);
            }

            returned[line.Id] = after;
            lines.Add(ReturnLine.Create(line, item, before, currency));
        }

        return Return.Create(returnId, Id, LocationId, lines, actor, fingerprint, now);
    }
}
