using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Rules.GetRules;

/// <summary>The rules that count now, each in words and as it is written.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetRulesQuery : IQuery<IReadOnlyList<ShopRuleResponse>>;

/// <param name="Uses">How many orders used its code. Empty for a rule without one.</param>
/// <param name="Problem">Why it does not count. Only if this version cannot read a rule of an earlier one.</param>
public sealed record ShopRuleResponse(string Key, string Name, string Sentence, JsonObject Value, string? Problem = null, int? Uses = null);

internal sealed class GetRulesQueryHandler(IConfigurationReader configuration, RuleText text, IReadDb db, Currency currency) : IQueryHandler<GetRulesQuery, IReadOnlyList<ShopRuleResponse>>
{
    public async Task<Result<IReadOnlyList<ShopRuleResponse>>> HandleAsync(GetRulesQuery query, CancellationToken ct)
    {
        var items = await configuration.GetItemsAsync(RulesSection.SectionName, ct);
        var rules = items.Select(i => RuleFile.Read(i.Key, i.Value, currency, [])).OfType<ShopRule>().OrderBy(r => r.Position).ThenBy(r => r.Key, StringComparer.Ordinal).ToList();
        var words = await text.SayAsync(rules, ct);
        var codes = rules.Select(r => r.Coupon?.Code).OfType<string>().ToList();
        var uses = await db.Query<OrderRule>().Where(r => codes.Contains(r.Code!) && db.Query<Order>().Any(o => o.Id == r.OrderId && o.Status != OrderStatus.Cancelled))
            .GroupBy(r => r.Code!).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var readable = rules.ConvertAll(r => new ShopRuleResponse(r.Key, r.Name, words[r.Key].Whole, RuleFile.Write(r), Uses: r.Coupon is { } coupon ? uses.GetValueOrDefault(coupon.Code) : null));
        return items.Where(i => !words.ContainsKey(i.Key)).Select(i =>
        {
            var problems = new List<(string Field, string Message)>();
            RuleFile.Read(i.Key, i.Value, currency, problems);
            return new ShopRuleResponse(i.Key, i.Value["name"]?.ToString() ?? i.Key, "", i.Value, string.Join(" ", problems.Select(p => p.Message)));
        }).Concat(readable).ToList();
    }
}
