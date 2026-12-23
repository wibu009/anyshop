using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Domain.Returns;

/// <summary>Goods that came back from an order. Never edited. Created only through <see cref="Order.TakeBack"/>.</summary>
public sealed class Return
{
    private readonly List<ReturnLine> _lines = [];

    private Return()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid LocationId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<ReturnLine> Lines => _lines;

    internal static Return Create(
        Guid id, Guid orderId, Guid locationId, IEnumerable<OrderLine> lines, Actor actor, string fingerprint, DateTimeOffset now)
    {
        var goodsReturn = new Return
        {
            Id = id, OrderId = orderId, LocationId = locationId, CreatedAt = now, Actor = actor, Fingerprint = fingerprint,
        };
        goodsReturn._lines.AddRange(lines.Select(ReturnLine.WholeLine));
        return goodsReturn;
    }
}
