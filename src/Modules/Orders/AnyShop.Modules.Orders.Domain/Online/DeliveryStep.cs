using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Online;

public enum DeliveryStepKind
{
    Packed,

    /// <summary>The goods are at a place on their way, such as a post office.</summary>
    AtPlace,

    /// <summary>They travel between the places of the carrier.</summary>
    Moving,

    /// <summary>Somebody brings them to the customer now.</summary>
    OutForDelivery,

    /// <summary>They come later than expected. The order has the new date.</summary>
    Delayed,

    /// <summary>Nobody could take the goods.</summary>
    Failed,
    TryAgain,
}

/// <summary>
/// Something that happened to the goods on the way to the customer, who can read it. What the order and its shipments say
/// themselves, such as when they left, is not repeated here.
/// </summary>
public sealed class DeliveryStep
{
    private DeliveryStep()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public DeliveryStepKind Kind { get; private set; }

    /// <summary>For example the city, or the name of the post office.</summary>
    public string? Place { get; private set; }

    /// <summary>Words for the customer.</summary>
    public string? Note { get; private set; }
    public DateTimeOffset At { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static DeliveryStep Create(Guid id, Guid orderId, DeliveryStepKind kind, string? place, string? note, Actor actor, DateTimeOffset at) =>
        new() { Id = id, OrderId = orderId, Kind = kind, Place = place, Note = note, Actor = actor, At = at };

    /// <summary>Somebody may have written a name or an address into it (rule 10.2).</summary>
    public void Forget() => (Place, Note) = (null, null);
}
