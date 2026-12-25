using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Customers;

public enum PointMoveKind
{
    /// <summary>For something the customer bought.</summary>
    Earned,

    /// <summary>They made an order cheaper.</summary>
    Spent,

    /// <summary>Goods came back, so their points go too.</summary>
    TakenBack,

    /// <summary>Goods came back that points had made cheaper.</summary>
    GivenBack,

    /// <summary>A person changed them and said why.</summary>
    Corrected,
}

/// <summary>Everything that changed the points of a customer (rule 7.10). Rows are only ever added.</summary>
public sealed class PointMove
{
    private PointMove()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public PointMoveKind Kind { get; private set; }

    /// <summary>Negative if the customer has less afterwards.</summary>
    public long Points { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? ReturnId { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static PointMove ForOrder(Guid customerId, PointMoveKind kind, long points, Guid orderId, Guid? returnId, Actor actor, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), CustomerId = customerId, Kind = kind, Points = points, OrderId = orderId, ReturnId = returnId, Actor = actor, CreatedAt = now };

    /// <param name="id">Chosen by the client, so nobody corrects something twice by accident.</param>
    public static PointMove Correct(Guid id, Guid customerId, long points, string reason, Actor actor, DateTimeOffset now) =>
        new() { Id = id, CustomerId = customerId, Kind = PointMoveKind.Corrected, Points = points, Reason = reason, Actor = actor, CreatedAt = now };
}
