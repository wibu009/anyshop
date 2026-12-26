using AnyShop.Common.Domain;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Repairs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Repairs;

/// <summary>What the shop has of its customers. What is promised first comes first.</summary>
/// <param name="Open">Only what is still here. Otherwise everything, the newest first.</param>
/// <param name="Text">A number of a repair, a serial number, a name, or a complete phone number.</param>
[Requires(Permission.RepairGoods, Permission.Sell)]
public sealed record GetRepairsQuery(bool Open, string? Text) : IQuery<IReadOnlyList<RepairSummary>>;

/// <param name="IsLate">It was promised for an earlier day.</param>
public sealed record RepairSummary(
    Guid Id, string Number, Guid LocationId, string Customer, string Phone, string Item, string? Serial, string Status, bool IsUnderWarranty, decimal? Estimate, DateOnly? PromisedOn, bool IsLate, DateTimeOffset CreatedAt);

[Requires(Permission.RepairGoods, Permission.Sell)]
public sealed record GetRepairQuery(Guid Id) : IQuery<RepairResponse>;

/// <param name="OrderId">The sale of it, if the shop sold it.</param>
/// <param name="SaleId">The sale that paid for the repair.</param>
/// <param name="IsMasked">The role of the reader does not allow full contact details.</param>
public sealed record RepairResponse(
    RepairSummary Summary, string Fault, string? Accessories, Guid? OrderId, string? OrderNumber, Guid? SaleId, string? SaleNumber, DateTimeOffset? ClosedAt, bool IsMasked, bool IsRemoved, ActorResponse Actor,
    IReadOnlyList<RepairStepResponse> Steps, IReadOnlyList<RepairPartResponse> Parts);

public sealed record RepairStepResponse(Guid Id, string Status, string? Note, decimal? Estimate, DateTimeOffset At, ActorResponse Actor);

public sealed record RepairPartResponse(Guid Id, Guid VariantId, string Name, string? Serial, decimal Quantity, UnitOfMeasure Unit);

internal sealed class GetRepairsQueryHandler(IReadDb db, ISettings settings, ICurrentAccess access, TimeProvider clock) : IQueryHandler<GetRepairsQuery, IReadOnlyList<RepairSummary>>
{
    private const int Most = 200;

    public async Task<Result<IReadOnlyList<RepairSummary>>> HandleAsync(GetRepairsQuery query, CancellationToken ct)
    {
        var mine = access.Get().LocationIds;
        var repairs = db.Query<Repair>().Where(r => (mine == null || mine.Contains(r.LocationId)) && (!query.Open || r.ClosedAt == null));
        if (query.Text?.Trim() is { Length: > 0 and <= 100 } text && !text.Contains('\0'))
        {
            var (lower, upper, digits) = (text.ToLowerInvariant(), text.ToUpperInvariant(), string.Concat(text.Where(char.IsAsciiDigit)));
            var key = digits.Length >= 8 ? OrderContact.KeyOf(digits) : null;
            repairs = repairs.Where(r => r.Number == upper || (r.Serial != null && r.Serial.ToUpper() == upper) || (key != null && r.PhoneKey == key) || r.CustomerName.ToLower().Contains(lower));
        }

        var found = await (query.Open ? repairs.OrderBy(r => r.PromisedOn == null).ThenBy(r => r.PromisedOn).ThenBy(r => r.CreatedAt) : repairs.OrderByDescending(r => r.CreatedAt)).Take(Most).ToListAsync(ct);
        var today = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());
        return Result.From<IReadOnlyList<RepairSummary>>(found.ConvertAll(r => r.Summarize(today, access.Get())));
    }
}

internal sealed class GetRepairQueryHandler(IReadDb db, ISettings settings, IActorNames actorNames, ICurrentAccess access, TimeProvider clock) : IQueryHandler<GetRepairQuery, RepairResponse>
{
    public async Task<Result<RepairResponse>> HandleAsync(GetRepairQuery query, CancellationToken ct)
    {
        var reader = access.Get();
        if (await db.Query<Repair>().Include(r => r.Steps).Include(r => r.Parts).SingleOrDefaultAsync(r => r.Id == query.Id, ct) is not { } repair || !reader.CanUse(repair.LocationId))
        {
            return RepairErrors.NotFound;
        }

        var sold = repair.OrderLineId is { } lineId ? await db.Query<Order>().Where(o => o.Lines.Any(l => l.Id == lineId)).Select(o => new { o.Id, o.Number }).SingleAsync(ct) : null;
        var sale = repair.SaleId is { } saleId ? await db.Query<Order>().Where(o => o.Id == saleId).Select(o => o.Number).SingleAsync(ct) : null;
        var names = await actorNames.LoadAsync(repair.Steps.Select(s => s.Actor).Append(repair.Actor), ct);
        return new RepairResponse(repair.Summarize((await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow()), reader), repair.Fault, repair.Accessories, sold?.Id, sold?.Number, repair.SaleId, sale, repair.ClosedAt,
            !reader.Has(Permission.ViewContacts), repair.RemovedAt is not null, names[repair.Actor],
            [.. repair.Steps.OrderBy(s => s.At).Select(s => new RepairStepResponse(s.Id, s.Status.ToString(), s.Note, s.Estimate, s.At, names[s.Actor]))],
            [.. repair.Parts.Select(p => new RepairPartResponse(p.Id, p.VariantId, p.Name, p.Serial, p.Quantity, p.Unit))]);
    }
}

internal static class RepairSummaries
{
    public static RepairSummary Summarize(this Repair r, DateOnly today, Access reader) => new(r.Id, r.Number, r.LocationId, r.CustomerName, reader.Has(Permission.ViewContacts) ? r.Phone : Mask.Phone(r.Phone), r.Item, r.Serial,
        r.Status.ToString(), r.IsUnderWarranty, r.Estimate, r.PromisedOn, r.ClosedAt is null && r.Status != RepairStatus.Ready && r.PromisedOn < today, r.CreatedAt);
}
