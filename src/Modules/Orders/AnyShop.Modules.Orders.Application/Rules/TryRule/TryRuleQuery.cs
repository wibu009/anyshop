using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Rules.TryRule;

/// <summary>What a rule would have done to the last orders, together with the rules that count now. It changes nothing.</summary>
/// <param name="Key">Of the published rule that this one replaces, if there is one.</param>
[Requires(Permission.PrepareConfiguration)]
public sealed record TryRuleQuery(JsonObject? Rule, string? Key = null) : IQuery<RuleTrial>;

/// <param name="Problems">What is wrong with the rule, by field. Then there is nothing else.</param>
/// <param name="Orders">How many orders it looked at.</param>
/// <param name="Hits">In how many of them the rule would have done something.</param>
/// <param name="Discount">How much cheaper than without this rule these would have been together. Null for people who may not see reports.</param>
/// <param name="Examples">The newest ones. Empty for people who may not see orders.</param>
public sealed record RuleTrial(string? Sentence, IReadOnlyDictionary<string, string> Problems, int Orders, int Hits, decimal? Discount, IReadOnlyList<RuleExample> Examples);

public sealed record RuleExample(Guid OrderId, string Number, DateTimeOffset At, decimal Total, decimal Discount);

internal sealed class TryRuleQueryHandler(IReadDb db, ICatalog catalog, ShopRules shopRules, RuleText text, ICurrentAccess currentAccess, Currency currency) : IQueryHandler<TryRuleQuery, RuleTrial>
{
    private const int MostOrders = 300;
    private const int MostExamples = 10;

    public async Task<Result<RuleTrial>> HandleAsync(TryRuleQuery query, CancellationToken ct)
    {
        var key = string.IsNullOrEmpty(query.Key) ? "(new)" : query.Key;
        var problems = new List<(string Field, string Message)>();
        if (RuleFile.Read(key, query.Rule ?? [], currency, problems) is not { } rule)
        {
            return new RuleTrial(null, problems.GroupBy(p => p.Field).ToDictionary(g => g.Key, g => g.First().Message), 0, 0, null, []);
        }

        var access = currentAccess.Get();
        var locationIds = access.LocationIds;
        var orders = await db.Query<Order>().Include(o => o.Lines).Where(o => o.Status != OrderStatus.Cancelled && (locationIds == null || locationIds.Contains(o.LocationId)))
            .OrderByDescending(o => o.CreatedAt).Take(MostOrders).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync([.. orders.SelectMany(o => o.Lines).Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        // Hardly anybody has a code, so the others do not count here.
        var others = (await shopRules.GetAsync(ct)).Where(r => r.Key != key && r.Coupon is null).ToList();
        var hits = new List<RuleExample>();
        foreach (var order in orders)
        {
            var place = order.Channel == OrderChannel.Online ? RulePlace.Web : RulePlace.Counter;
            List<RuleLine> lines = [.. order.Lines.OrderBy(l => l.Position).Select(l => new RuleLine(variants.Value[l.VariantId].Kind, variants.Value[l.VariantId].ProductId, l.Quantity, l.UnitPrice, l.Unit != UnitOfMeasure.Piece))];
            var moment = await shopRules.GetMomentAsync(place, order.CreatedAt, ct);
            var outcome = RuleBook.Apply([.. others, rule], lines, moment, currency);
            if (outcome.Applied.Any(a => a.Rule == rule))
            {
                hits.Add(new RuleExample(order.Id, order.Number, order.CreatedAt, order.Total, outcome.Discounts.Sum() - RuleBook.Apply(others, lines, moment, currency).Discounts.Sum()));
            }
        }

        return new RuleTrial((await text.SayAsync([rule], ct))[key].Whole, new Dictionary<string, string>(), orders.Count, hits.Count,
            access.Has(Permission.ViewReports) ? hits.Sum(h => h.Discount) : null, access.Has(Permission.ViewOrders) ? [.. hits.Take(MostExamples)] : []);
    }
}
