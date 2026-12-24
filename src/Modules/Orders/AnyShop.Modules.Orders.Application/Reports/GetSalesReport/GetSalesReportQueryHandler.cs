using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Reports.GetSalesReport;

internal sealed class GetSalesReportQueryHandler(IReadDb db, ISettings settings, ICatalog catalog, Currency currency, ICurrentAccess currentAccess, TimeProvider clock)
    : IQueryHandler<GetSalesReportQuery, SalesReport>
{
    public async Task<Result<SalesReport>> HandleAsync(GetSalesReportQuery query, CancellationToken ct)
    {
        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        if (ReportPeriod.Create(calendar, query.From, query.To, clock.GetUtcNow()) is not { } period)
        {
            return ReportErrors.WrongPeriod;
        }

        var access = currentAccess.Get();
        var (locationIds, seesCosts) = (access.LocationIds, access.Has(Permission.ViewCosts));
        var orders = db.Query<Order>().Where(o => (query.LocationId == null || o.LocationId == query.LocationId)
            && (locationIds == null || locationIds.Contains(o.LocationId)));
        var sold = orders.Where(o => o.HandedOverAt >= period.Start && o.HandedOverAt < period.End);
        var returned = db.Query<Return>().Where(r => r.CreatedAt >= period.Start && r.CreatedAt < period.End)
            .Join(orders, r => r.OrderId, o => o.Id, (r, o) => new { r.CreatedAt, r.Lines, WasSold = o.HandedOverAt != null });
        var decimals = currency.Decimals;

        // The database adds up quarters of an hour, because every time zone and every start of a day begins with one.
        var days = new SortedDictionary<DateOnly, Sums>();
        for (var day = period.From; day <= period.To; day = day.AddDays(1))
        {
            days[day] = new Sums();
        }

        Sums At(int year, int month, int day, int hour, int quarter) =>
            days[calendar.DayOf(new DateTimeOffset(year, month, day, hour, quarter * 15, 0, TimeSpan.Zero))];

        foreach (var x in await sold.GroupBy(o => new
            {
                o.HandedOverAt!.Value.Year, o.HandedOverAt.Value.Month, o.HandedOverAt.Value.Day, o.HandedOverAt.Value.Hour, Quarter = o.HandedOverAt.Value.Minute / 15,
            })
            .Select(g => new { g.Key, Orders = g.Count(), Fees = g.Sum(o => o.DeliveryFee) }).ToListAsync(ct))
        {
            var sums = At(x.Key.Year, x.Key.Month, x.Key.Day, x.Key.Hour, x.Key.Quarter);
            sums.Orders += x.Orders;
            sums.Fees += x.Fees;
        }

        foreach (var x in await sold.SelectMany(o => o.Lines, (o, l) => new { At = o.HandedOverAt!.Value, Line = l })
            .GroupBy(x => new { x.At.Year, x.At.Month, x.At.Day, x.At.Hour, Quarter = x.At.Minute / 15 })
            .Select(g => new
            {
                g.Key, Sold = g.Sum(x => x.Line.LineTotal), Tax = g.Sum(x => x.Line.TaxAmount), Discounts = g.Sum(x => x.Line.Discount + x.Line.OrderDiscount),
                // Rounded like the profit on the page of an order, so both show the same.
                Cost = g.Sum(x => Math.Round(x.Line.UnitCost * x.Line.Quantity, decimals)),
            }).ToListAsync(ct))
        {
            var sums = At(x.Key.Year, x.Key.Month, x.Key.Day, x.Key.Hour, x.Key.Quarter);
            sums.Sold += x.Sold;
            sums.Tax += x.Tax;
            sums.Discounts += x.Discounts;
            sums.Cost += x.Cost;
        }

        var earlier = db.Query<Return>().SelectMany(r => r.Lines, (r, l) => new { At = r.CreatedAt, l.OrderLineId, l.Quantity });
        var returnLines = returned.SelectMany(r => r.Lines, (r, l) => new { At = r.CreatedAt, r.WasSold, Line = l })
            .Join(db.Query<OrderLine>(), x => x.Line.OrderLineId, l => l.Id, (x, l) => new
            {
                x.At, x.WasSold, x.Line, l.VariantId, Whole = l.Quantity, Total = Math.Round(l.UnitCost * l.Quantity, decimals),
                Before = earlier.Where(e => e.OrderLineId == l.Id && e.At < x.At).Sum(e => e.Quantity),
            })
            // The cost is divided like the price (rule 1.6), so the parts of a line never add up to more or less than the line.
            .Select(x => new
            {
                x.At, x.WasSold, x.Line, x.VariantId, IsBack = x.Line.Condition == ReturnCondition.Resellable,
                Part = Math.Round(x.Total * (x.Before + x.Line.Quantity) / x.Whole, decimals) - Math.Round(x.Total * x.Before / x.Whole, decimals),
            })
            // Nobody bought the goods of a failed delivery. They only cost the shop something if they broke or got lost on the way.
            .Where(x => x.WasSold || !x.IsBack)
            .Select(x => new
            {
                x.At, x.VariantId, Amount = x.WasSold ? x.Line.Amount : 0, TaxAmount = x.WasSold ? x.Line.TaxAmount : 0, Quantity = x.WasSold ? x.Line.Quantity : 0,
                // Broken and lost goods are not in stock again, so their cost stays with the shop.
                Cost = !x.WasSold ? -x.Part : x.IsBack ? x.Part : 0,
            });
        foreach (var x in await returnLines.GroupBy(x => new { x.At.Year, x.At.Month, x.At.Day, x.At.Hour, Quarter = x.At.Minute / 15 })
            .Select(g => new { g.Key, Amount = g.Sum(x => x.Amount), Tax = g.Sum(x => x.TaxAmount), Cost = g.Sum(x => x.Cost) }).ToListAsync(ct))
        {
            var sums = At(x.Key.Year, x.Key.Month, x.Key.Day, x.Key.Hour, x.Key.Quarter);
            sums.Returned += x.Amount;
            sums.Tax -= x.Tax;
            sums.Cost -= x.Cost;
        }

        var products = (await sold.SelectMany(o => o.Lines).GroupBy(l => l.VariantId).Select(g => new
            {
                VariantId = g.Key, Quantity = g.Sum(l => l.Quantity), Net = g.Sum(l => l.LineTotal - l.TaxAmount), Cost = g.Sum(l => Math.Round(l.UnitCost * l.Quantity, decimals)),
            }).ToListAsync(ct))
            .Concat(await returnLines.GroupBy(x => x.VariantId).Select(g => new
            {
                VariantId = g.Key, Quantity = -g.Sum(x => x.Quantity), Net = -g.Sum(x => x.Amount - x.TaxAmount), Cost = -g.Sum(x => x.Cost),
            }).ToListAsync(ct))
            .GroupBy(x => x.VariantId)
            .Select(g => (VariantId: g.Key, Quantity: g.Sum(x => x.Quantity), Net: g.Sum(x => x.Net), Cost: g.Sum(x => x.Cost)))
            .OrderByDescending(x => x.Net).ThenBy(x => x.VariantId).ToList();
        var variants = await catalog.GetVariantsAsync([.. products.Select(x => x.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        return new SalesReport(period.From, period.To, period.Today, Sums.Add(days.Values).ToFigures(seesCosts),
            [.. days.Select(d => new SalesOfDay(d.Key, d.Value.ToFigures(seesCosts)))],
            [
                .. products.Select(x => new SalesOfProduct(x.VariantId, variants.Value[x.VariantId].Label, variants.Value[x.VariantId].Sku, x.Quantity, x.Net,
                    seesCosts ? x.Net - x.Cost : null)),
            ]);
    }

    private sealed class Sums
    {
        public int Orders { get; set; }
        public decimal Sold { get; set; }
        public decimal Returned { get; set; }
        public decimal Tax { get; set; }
        public decimal Discounts { get; set; }
        public decimal Fees { get; set; }
        public decimal Cost { get; set; }

        public static Sums Add(IReadOnlyCollection<Sums> all) => new()
        {
            Orders = all.Sum(s => s.Orders), Sold = all.Sum(s => s.Sold), Returned = all.Sum(s => s.Returned), Tax = all.Sum(s => s.Tax),
            Discounts = all.Sum(s => s.Discounts), Fees = all.Sum(s => s.Fees), Cost = all.Sum(s => s.Cost),
        };

        public SalesFigures ToFigures(bool withCosts)
        {
            var net = Sold - Returned - Tax;
            return new SalesFigures(Orders, Sold, Returned, Tax, net, Discounts, Fees, withCosts ? Cost : null, withCosts ? net - Cost : null);
        }
    }
}
