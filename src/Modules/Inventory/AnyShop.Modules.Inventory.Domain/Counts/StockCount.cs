using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Counts;

/// <summary>
/// People count the shelves while the shop stays open. The count remembers what was expected when it started, and
/// posting adds only the difference, so sales and receipts during the count stay correct (rule 3.6).
/// </summary>
public sealed class StockCount
{
    private readonly List<StockCountLine> _lines = [];

    private StockCount()
    {
    }

    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }
    public CountStatus Status { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public IReadOnlyCollection<StockCountLine> Lines => _lines;

    public static StockCount Start(Guid id, Guid locationId, IEnumerable<StockCountLine> lines, Actor actor, DateTimeOffset now)
    {
        var count = new StockCount { Id = id, LocationId = locationId, Status = CountStatus.Open, StartedAt = now, Actor = actor };
        count._lines.AddRange(lines);
        return count;
    }

    public Result CheckOpen() => Status == CountStatus.Open ? Result.Success : CountErrors.Closed(Status);

    public Result Finish(CountStatus status, DateTimeOffset now)
    {
        var open = CheckOpen();
        if (open.IsSuccess)
        {
            (Status, FinishedAt) = (status, now);
        }

        return open;
    }
}
