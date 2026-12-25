using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Stock;

/// <summary>Finds the batches of products that have them (rule 2.16). Every caller has locked the variants before.</summary>
internal sealed class Batches(IStockRepository stock, ISettings settings, TimeProvider clock)
{
    public async Task<DateOnly> GetTodayAsync(CancellationToken ct) => (await BusinessCalendar.LoadAsync(settings, ct)).DateOf(clock.GetUtcNow());

    public async Task<BatchShelf> OpenAsync(IEnumerable<StockLine> lines, CancellationToken ct)
    {
        var ids = lines.Where(l => l.Variant.HasBatches).Select(l => l.Variant.Id).Distinct().ToList();
        return ids.Count == 0 ? BatchShelf.Empty : new BatchShelf([.. await stock.GetBatchesAsync(ids, ct)], await GetTodayAsync(ct), stock.Add, clock.GetUtcNow());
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

        var batches = (await stock.GetBatchesAsync(ids, ct)).ToDictionary(b => b.Id);
        // Both halves of an exchange have the same ID, so the reason says which of them it is.
        var moved = (await stock.GetMovementsOfAsync([sourceId, .. backIds], ids, ct)).Where(m => m.BatchId is not null
            && (roadId is null ? (m.SourceId == sourceId && m.Reason == MovementReason.Sale) || (backIds.Contains(m.SourceId) && m.Reason == MovementReason.Return) : m.LocationId == roadId));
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

        // Goods from before the product had batches cannot exist, but somebody has to put the rest somewhere.
        return rest > 0 ? parts.Append(line with { Quantity = rest, Lot = Lot.Unknown }) : parts;
    }
}

/// <summary>The batches of some products, at all locations.</summary>
internal sealed class BatchShelf(List<StockBatch> batches, DateOnly today, Action<StockBatch> add, DateTimeOffset now)
{
    public static BatchShelf Empty { get; } = new([], default, _ => { }, default);

    /// <summary>What is in the building and nobody may sell any more.</summary>
    public decimal ExpiredAt(Guid variantId, Guid locationId) => At(variantId, locationId).Where(b => b.IsExpired(today)).Sum(b => b.OnHand);

    /// <returns>Which batches the goods come from, or null if there is not enough.</returns>
    /// <param name="alsoExpired">Expired goods can be thrown away, but not be sold.</param>
    public IReadOnlyList<(StockBatch Batch, decimal Quantity)>? Take(StockLine line, Guid locationId, bool alsoExpired)
    {
        var from = At(line.Variant.Id, locationId).Where(b => b.OnHand > 0 && (line.BatchId is { } id ? b.Id == id : alsoExpired || !b.IsExpired(today))).ToList();
        if (from.Sum(b => b.OnHand) < line.Quantity)
        {
            return null;
        }

        return Remove(from, line.Quantity, out _);
    }

    /// <summary>The goods are gone already. If the batches do not have that much, the last one goes below zero.</summary>
    public IReadOnlyList<(StockBatch Batch, decimal Quantity)> TakeInAnyCase(StockLine line, Guid locationId)
    {
        var there = At(line.Variant.Id, locationId).ToList();
        // Nobody uses expired goods if there are others.
        var parts = Remove([.. there.Where(b => b.OnHand > 0).OrderBy(b => b.IsExpired(today))], line.Quantity, out var rest);
        if (rest > 0)
        {
            var gap = Find(line.Variant.Id, locationId, Lot.Unknown);
            gap.Move(-rest);
            parts.Add((gap, rest));
        }

        return parts;
    }

    /// <summary>Puts goods into their batch. What was used before it arrived is filled up first.</summary>
    public IReadOnlyList<(StockBatch Batch, decimal Quantity)> Put(StockLine line, Guid locationId)
    {
        // Nobody knows the date of what turned up. The latest one that was ever here is the best guess.
        var lot = line.Lot is { } named && named != Lot.Unknown ? named
            : At(line.Variant.Id, locationId).Select(b => (b.OnHand > 0, Lot: new Lot(b.Code, b.ExpiresOn))).Where(b => b.Lot != Lot.Unknown).OrderBy(b => b.Item1).LastOrDefault().Lot ?? Lot.Unknown;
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
            var batch = Find(line.Variant.Id, locationId, lot);
            batch.Move(rest);
            parts.Add((batch, rest));
        }

        return parts;
    }

    /// <summary>What expires first comes first.</summary>
    private IEnumerable<StockBatch> At(Guid variantId, Guid locationId) => batches.Where(b => b.VariantId == variantId && b.LocationId == locationId).OrderBy(b => b.ExpiresOn).ThenBy(b => b.Id);

    private StockBatch Find(Guid variantId, Guid locationId, Lot lot)
    {
        if (At(variantId, locationId).FirstOrDefault(b => b.Code == lot.Code && b.ExpiresOn == lot.ExpiresOn) is { } known)
        {
            return known;
        }

        var batch = StockBatch.Create(variantId, locationId, lot.Code, lot.ExpiresOn, now);
        batches.Add(batch);
        add(batch);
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
