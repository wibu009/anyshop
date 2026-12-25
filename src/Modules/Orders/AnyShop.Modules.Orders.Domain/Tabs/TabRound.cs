using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Tabs;

/// <summary>What a table ordered at one time. Whoever makes it gets it as one slip.</summary>
public sealed class TabRound
{
    private TabRound()
    {
    }

    /// <summary>Chosen by the client, so sending it again adds nothing.</summary>
    public Guid Id { get; private set; }
    public Guid TabId { get; private set; }

    /// <summary>Counts up within the tab.</summary>
    public int Number { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;

    public static TabRound Create(Guid id, Actor actor, string fingerprint, DateTimeOffset now) =>
        new() { Id = id, Actor = actor, Fingerprint = fingerprint, CreatedAt = now };

    internal void Join(Tab tab, int number) => (TabId, Number) = (tab.Id, number);
}
