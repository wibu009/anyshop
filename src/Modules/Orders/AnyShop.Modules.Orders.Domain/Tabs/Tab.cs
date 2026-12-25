using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Tabs;

/// <summary>
/// What a table has ordered and not paid yet (rule 5.22). It is no order: it holds no stock and no money. When guests pay,
/// a normal counter sale takes over their lines.
/// </summary>
public sealed class Tab
{
    /// <summary>As many as one sale can have.</summary>
    private const int MaxOpenLines = 200;

    private readonly List<TabRound> _rounds = [];
    private readonly List<TabLine> _lines = [];
    private readonly List<TabRemoval> _removals = [];

    private Tab()
    {
    }

    /// <summary>Chosen by the client.</summary>
    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }

    /// <summary>For example "Table 4". Only one open tab at a location has it.</summary>
    public string Name { get; private set; } = null!;

    /// <summary>Tells names apart, in any letter case and however the letters were typed.</summary>
    public string NameKey { get; private set; } = null!;
    public DateTimeOffset OpenedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public IReadOnlyCollection<TabRound> Rounds => _rounds;
    public IReadOnlyCollection<TabLine> Lines => _lines;

    /// <summary>What came off without being paid.</summary>
    public IReadOnlyCollection<TabRemoval> Removals => _removals;

    public static string KeyOf(string name) => name.Trim().Normalize().ToLowerInvariant();

    public static Tab Open(Guid id, Guid locationId, string name, DateTimeOffset now) =>
        new() { Id = id, LocationId = locationId, Name = name, NameKey = KeyOf(name), OpenedAt = now };

    public Result Add(TabRound round, IReadOnlyList<TabLine> lines)
    {
        if (_lines.Count(l => l.Open > 0) + lines.Count > MaxOpenLines)
        {
            return TabErrors.TooLong(MaxOpenLines);
        }

        round.Join(this, _rounds.Count + 1);
        _rounds.Add(round);
        foreach (var line in lines)
        {
            line.Join(round, _lines.Count + 1);
            _lines.Add(line);
        }

        return Result.Success;
    }

    /// <summary>For guests who move to another table.</summary>
    public void Rename(string name) => (Name, NameKey) = (name, KeyOf(name));

    /// <summary>Takes something off, because it was a mistake or never came.</summary>
    /// <param name="open">How much of it the person saw. Otherwise two people could take it off twice.</param>
    public Result<TabLine> Cancel(Guid lineId, decimal quantity, decimal open, Actor actor, DateTimeOffset now)
    {
        if (_lines.SingleOrDefault(l => l.Id == lineId) is not { } line || line.Open != open || quantity > open)
        {
            return TabErrors.Changed(Name);
        }

        if (line.Unit == UnitOfMeasure.Piece && !Quantity.IsWhole(quantity))
        {
            return Error.InvalidField("quantity", "This is counted by pieces, so the quantity is a whole number, without dots or commas.");
        }

        line.Cancel(quantity);
        _removals.Add(TabRemoval.Create(line, quantity, actor, now));
        CloseIfDone(now);
        return line;
    }

    /// <summary>These lines are paid with an order now. The caller has checked that they are open.</summary>
    public void Settle(IEnumerable<(Guid LineId, decimal Quantity)> paid, DateTimeOffset now)
    {
        foreach (var (lineId, quantity) in paid)
        {
            _lines.Single(l => l.Id == lineId).Pay(quantity);
        }

        CloseIfDone(now);
    }

    /// <summary>
    /// A note can say something personal, and some people write the name of a guest here (rule 10.7). Only for a closed tab,
    /// because the counter needs both while guests sit there.
    /// </summary>
    public void Forget()
    {
        foreach (var line in _lines)
        {
            line.ForgetNote();
        }

        Rename("Removed");
    }

    private void CloseIfDone(DateTimeOffset now) => ClosedAt = _lines.All(l => l.Open == 0) ? now : null;
}
