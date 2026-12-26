using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Repairs;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Repairs;

/// <summary>What somebody at the counter bought here, and whether it is still under warranty.</summary>
/// <remarks>With a phone number, whoever does not work where it was sold only finds what is under warranty. The rest is nobody's business.</remarks>
/// <param name="Text">A serial number, the number of an order, or a complete phone number.</param>
[Requires(Permission.RepairGoods, Permission.Sell)]
public sealed record FindWarrantyQuery(string? Text) : IQuery<IReadOnlyList<SoldThing>>;

/// <param name="Until">The last day of the warranty. Empty if it was sold without one.</param>
/// <param name="HasComeBack">All of it was returned, so it does not belong to the customer any more.</param>
/// <param name="RepairNumber">The shop has it for a repair now.</param>
public sealed record SoldThing(
    Guid OrderLineId, Guid OrderId, string OrderNumber, string ProductName, string Options, string? Serial, decimal Quantity, UnitOfMeasure Unit, DateTimeOffset SoldAt, DateOnly? Until, bool IsUnderWarranty, bool HasComeBack,
    string? RepairNumber);

internal sealed class FindWarrantyQueryHandler(IReadDb db, IRepairStock stock, ICurrentAccess access, ISettings settings, TimeProvider clock) : IQueryHandler<FindWarrantyQuery, IReadOnlyList<SoldThing>>
{
    private const int Most = 100;

    /// <summary>With fewer digits, somebody could go through the numbers of strangers.</summary>
    private const int ShortestPhone = 8;

    public async Task<Result<IReadOnlyList<SoldThing>>> HandleAsync(FindWarrantyQuery query, CancellationToken ct)
    {
        var text = query.Text?.Trim() ?? "";
        if (text.Length is < 3 or > 64 || text.Contains('\0'))
        {
            return Result.From<IReadOnlyList<SoldThing>>([]);
        }

        var (upper, digits) = (text.ToUpperInvariant(), string.Concat(text.Where(char.IsAsciiDigit)));
        var key = digits.Length >= ShortestPhone && text.All(c => char.IsAsciiDigit(c) || "+ -.()".Contains(c)) ? OrderContact.KeyOf(digits) : null;
        // First the orders, because each of these three has an index.
        var orders = await db.Query<Order>().Where(o => o.Number == upper).Select(o => o.Id).ToListAsync(ct);
        if (key is not null)
        {
            orders.AddRange(await db.Query<Order>().Where(o => db.Query<Customer>().Any(c => c.Id == o.CustomerId && c.PhoneKey == key)).OrderByDescending(o => o.CreatedAt).Take(Most).Select(o => o.Id).ToListAsync(ct));
            orders.AddRange(await db.Query<OrderContact>().Where(c => c.PhoneKey == key).OrderByDescending(c => c.OrderId).Take(Most).Select(c => c.OrderId).ToListAsync(ct));
        }

        var serial = SerialNumber.Clean(text);
        var found = await db.Query<Order>().Where(o => o.HandedOverAt != null && o.FulfillmentStatus == FulfillmentStatus.Fulfilled)
            .SelectMany(o => o.Lines, (o, l) => new { Order = o, Line = l })
            .Where(x => orders.Contains(x.Line.OrderId) || x.Line.Serial == serial)
            .OrderByDescending(x => x.Order.HandedOverAt).ThenBy(x => x.Line.Position).Take(Most)
            .Select(x => new
            {
                x.Line, x.Order.Number, x.Order.LocationId, x.Order.HandedOverAt, Returned = db.Query<ReturnLine>().Where(r => r.OrderLineId == x.Line.Id).Sum(r => r.Quantity),
                Repair = db.Query<Repair>().Where(r => r.OrderLineId == x.Line.Id && r.ClosedAt == null).Select(r => r.Number).FirstOrDefault(),
            }).ToListAsync(ct);
        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var today = calendar.DayOf(clock.GetUtcNow());
        var pieces = found.Where(x => x.Line.UnitId is not null).Select(x => (x.Line.UnitId!.Value, x.Line.OrderId)).ToList();
        var stillSold = await stock.GetStillSoldAsync(pieces, ct);
        var things = found.ConvertAll(x =>
        {
            var until = Warranty.EndOf(calendar, x.HandedOverAt, x.Line.WarrantyMonths);
            return (x.LocationId, Thing: new SoldThing(x.Line.Id, x.Line.OrderId, x.Number, x.Line.ProductName, x.Line.Options, x.Line.Serial, x.Line.Quantity, x.Line.Unit, x.HandedOverAt!.Value, until, until >= today, x.Returned >= x.Line.Quantity || (x.Line.UnitId is { } unit && !stillSold.Contains((unit, x.Line.OrderId))), x.Repair));
        });
        return Result.From<IReadOnlyList<SoldThing>>([.. things.Where(t => t.Thing.OrderNumber == upper || t.Thing.Serial == serial || access.Get().CanUse(t.LocationId) || t.Thing is { IsUnderWarranty: true, HasComeBack: false }).Select(t => t.Thing)]);
    }
}
