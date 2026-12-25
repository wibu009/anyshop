using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Making;

/// <summary>
/// Somebody made everything of one round of a table or of one order (rule 5.23). What still has to be made is only read from
/// the rounds and orders, so it can never differ from them.
/// </summary>
public sealed class MadeTicket
{
    private MadeTicket()
    {
    }

    /// <summary>The ID of the round or the order.</summary>
    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }
    public DateTimeOffset MadeAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static MadeTicket Create(Guid id, Guid locationId, Actor actor, DateTimeOffset now) => new() { Id = id, LocationId = locationId, Actor = actor, MadeAt = now };
}
