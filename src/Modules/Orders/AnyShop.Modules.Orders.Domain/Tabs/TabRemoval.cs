using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Tabs;

/// <summary>Something that came off a tab, so nobody paid for it. The owner sees who does that a lot.</summary>
public sealed class TabRemoval
{
    private TabRemoval()
    {
    }

    public Guid Id { get; private set; }
    public Guid TabId { get; private set; }
    public Guid LineId { get; private set; }
    public decimal Quantity { get; private set; }

    /// <summary>What it would have cost, before tax if the shop adds it.</summary>
    public decimal Amount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    internal static TabRemoval Create(TabLine line, decimal quantity, Actor actor, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), TabId = line.TabId, LineId = line.Id, Quantity = quantity, Amount = line.UnitPrice * quantity, Actor = actor, CreatedAt = now };
}
