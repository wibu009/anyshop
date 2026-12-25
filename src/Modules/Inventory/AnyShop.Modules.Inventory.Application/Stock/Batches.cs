using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Stock;

/// <summary>Finds the batches of products that have them (rule 2.16). Every caller has locked the variants before.</summary>
internal sealed class Batches(IStockRepository stock, ISettings settings, TimeProvider clock)
{
    public async Task<DateOnly> GetTodayAsync(CancellationToken ct) => (await BusinessCalendar.LoadAsync(settings, ct)).DateOf(clock.GetUtcNow());

    public async Task<BatchShelf> OpenAsync(IEnumerable<StockLine> lines, CancellationToken ct, params Guid[] locationIds)
    {
        var ids = lines.Where(l => l.Variant.HasBatches).Select(l => l.Variant.Id).Distinct().ToList();
        if (ids.Count == 0)
        {
            return BatchShelf.Empty;
        }

        var (calendar, now) = (await BusinessCalendar.LoadAsync(settings, ct), clock.GetUtcNow());
        return new BatchShelf([.. await stock.GetBatchesAsync(ids, locationIds, calendar.DateOf(now), ct)], calendar, stock, now);
    }

    /// <summary>What left with an order or a transfer and has not come back, so it can go back to where it belongs.</summary>
    /// <param name="sourceId">The order or the transfer.</param>
    /// <param name="backIds">The returns of the order before this one.</param>
    /// <param name="roadId">Only for a transfer: where its goods are while they are on their way.</param>
    public async Task<BatchPool> FindSentAsync(Guid sourceId, IReadOnlyCollection<Guid> backIds, IEnumerable<StockLine> lines, Guid? roadId, CancellationToken ct)
    {
        var ids = lines.Where(l => l.Variant.HasBatches).Select(l => l.Variant.Id).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new BatchPool([]);
        }

        // Both halves of an exchange have the same ID, so the reason says which of them it is.
        var moved = (await stock.GetMovementsOfAsync([sourceId, .. backIds], ids, ct)).Where(m => m.BatchId is not null
            && (roadId is null ? (m.SourceId == sourceId && m.Reason == MovementReason.Sale) || (backIds.Contains(m.SourceId) && m.Reason == MovementReason.Return) : m.LocationId == roadId)).ToList();
        var batches = await stock.GetBatchesAsync([.. moved.Select(m => m.BatchId!.Value).Distinct()], ct);
        return new BatchPool([.. moved.GroupBy(m => (m.VariantId, batches[m.BatchId!.Value].Code, batches[m.BatchId.Value].ExpiresOn))
            .Select(g => new SentBatch(g.Key.VariantId, new Lot(g.Key.Code, g.Key.ExpiresOn), g.First().BatchId!.Value, roadId is null ? -g.Sum(m => m.Quantity) : g.Sum(m => m.Quantity))).Where(b => b.Left > 0)]);
    }
}

internal sealed class SentBatch(Guid variantId, Lot lot, Guid batchId, decimal left)
{
    public Guid VariantId { get; } = variantId;
    public Lot Lot { get; } = lot;
    public Guid BatchId { get; } = batchId;
    public decimal Left { get; set; } = left;
}

/// <summary>Divides goods that come back or arrive among the batches that they were sent from.</summary>
internal sealed class BatchPool(List<SentBatch> batches)
{
    /// <summary>What expires first is counted first, so nothing gets a later date than it has.</summary>
    public IEnumerable<StockLine> Split(StockLine line)
    {
        if (!line.Variant.HasBatches)
        {
            return [line];
        }

        var parts = new List<StockLine>();
        var rest = line.Quantity;
        foreach (var batch in batches.Where(b => b.VariantId == line.Variant.Id && b.Left > 0).OrderBy(b => b.Lot.ExpiresOn).ThenBy(b => b.BatchId))
        {
            var part = Math.Min(rest, batch.Left);
            if (part <= 0)
            {
                break;
            }

            (batch.Left, rest) = (batch.Left - part, rest - part);
            parts.Add(line with { Quantity = part, Lot = batch.Lot, BatchId = batch.BatchId });
        }

        return rest > 0 ? parts.Append(line with { Quantity = rest }) : parts;
    }
}

/// <summary>The batches of some products that a movement can touch, at the locations that take part in it.</summary>
/// <param name="batches">Everything that is not empty, and what is empty but still good.</param>
internal sealed class BatchShelf(List<StockBatch> batches, BusinessCalendar calendar, IStockRepository stock, DateTimeOffset now)
{
    /// <summary>For products without batches, which never ask it.</summary>
    public static BatchShelf Empty { get; } = new([], null!, null!, default);

    /// <summary>What is in the building and nobody may sell any more.</summary>
    public decimal ExpiredAt(Guid variantId, Guid locationId) => At(variantId, locationId).Where(b => b.IsExpired(Today)).Sum(b => b.OnHand);

    /// <summary>What is left of one batch that has expired, or 0 if it is still good.</summary>
    public decimal ExpiredIn(Guid batchId, Guid locationId) => batches.Where(b => b.Id == batchId && b.LocationId == locationId && b.IsExpired(Today)).Sum(b => b.OnHand);

    /// <returns>Which batches the goods come from, or null if there is not enough.</returns>
    /// <param name="alsoExpired">Expired goods can be thrown away, but not be sold.</param>
    public IReadOnlyList<(StockBatch Batch, decimal Quantity)>? Take(StockLine line, Guid locationId, bool alsoExpired)
    {
        var there = At(line.Variant.Id, locationId).Where(b => b.OnHand > 0);
        var from = (line.BatchId is { } id ? there.Where(b => b.Id == id) : line.GoneSince is not null ? GoodFirst(there, line) : alsoExpired ? there : there.Where(b => !b.IsExpired(Today))).ToList();
        return from.Sum(b => b.OnHand) < line.Quantity ? null : Remove(from, line.Quantity, out _);
    }

    /// <summary>The goods are gone already. If the batches do not have that much, somebody has to find out why.</summary>
    public async Task<IReadOnlyList<(StockBatch Batch, decimal Quantity)>> TakeInAnyCaseAsync(StockLine line, Guid locationId, CancellationToken ct)
    {
        var parts = Remove([.. GoodFirst(At(line.Variant.Id, locationId).Where(b => b.OnHand > 0), line)], line.Quantity, out var rest);
        if (rest > 0)
        {
            var gap = await FindAsync(line.Variant.Id, locationId, Lot.Unknown, ct);
            gap.Move(-rest);
            parts.Add((gap, rest));
        }

        return parts;
    }

    /// <summary>Puts goods into their batch. What was used before it arrived is filled up first.</summary>
    public async Task<IReadOnlyList<(StockBatch Batch, decimal Quantity)>> PutAsync(StockLine line, Guid locationId, CancellationToken ct)
    {
        var parts = new List<(StockBatch, decimal)>();
        var rest = line.Quantity;
        foreach (var gap in At(line.Variant.Id, locationId).Where(b => b.OnHand < 0).ToList())
        {
            var part = Math.Min(rest, -gap.OnHand);
            if (part > 0)
            {
                gap.Move(part);
                parts.Add((gap, part));
                rest -= part;
            }
        }

        if (rest > 0)
        {
            var batch = await FindAsync(line.Variant.Id, locationId, line.Lot ?? Guess(line.Variant.Id, locationId), ct);
            batch.Move(rest);
            parts.Add((batch, rest));
        }

        return parts;
    }

    private DateOnly Today => calendar.DateOf(now);

    /// <summary>Nobody knows the date of what turned up. It is like what expires last there, or like the last good batch that was there.</summary>
    private Lot Guess(Guid variantId, Guid locationId) =>
        At(variantId, locationId).Where(b => b.ExpiresOn != Lot.Unknown.ExpiresOn && (b.OnHand > 0 || !b.IsExpired(Today))).OrderBy(b => b.OnHand > 0)
            .Select(b => new Lot(b.Code, b.ExpiresOn)).LastOrDefault() ?? Lot.Unknown;

    /// <summary>What was still good on the day when the goods left, and then the others.</summary>
    private IEnumerable<StockBatch> GoodFirst(IEnumerable<StockBatch> there, StockLine line)
    {
        var day = calendar.DateOf(line.GoneSince ?? now);
        return there.OrderBy(b => b.IsExpired(day));
    }

    /// <summary>What expires first comes first.</summary>
    private IEnumerable<StockBatch> At(Guid variantId, Guid locationId) => batches.Where(b => b.VariantId == variantId && b.LocationId == locationId).OrderBy(b => b.ExpiresOn).ThenBy(b => b.Id);

    private async Task<StockBatch> FindAsync(Guid variantId, Guid locationId, Lot lot, CancellationToken ct)
    {
        if (At(variantId, locationId).FirstOrDefault(b => b.Code == lot.Code && b.ExpiresOn == lot.ExpiresOn) is { } known)
        {
            return known;
        }

        // It can have been empty for a long time.
        var batch = await stock.FindBatchAsync(variantId, locationId, lot.Code, lot.ExpiresOn, ct);
        if (batch is null)
        {
            batch = StockBatch.Create(variantId, locationId, lot.Code, lot.ExpiresOn, now);
            stock.Add(batch);
        }

        batches.Add(batch);
        return batch;
    }

    private static List<(StockBatch Batch, decimal Quantity)> Remove(IReadOnlyList<StockBatch> from, decimal quantity, out decimal rest)
    {
        var parts = new List<(StockBatch, decimal)>();
        rest = quantity;
        foreach (var batch in from)
        {
            var part = Math.Min(rest, batch.OnHand);
            if (part <= 0)
            {
                break;
            }

            batch.Move(-part);
            parts.Add((batch, part));
            rest -= part;
        }

        return parts;
    }
}
