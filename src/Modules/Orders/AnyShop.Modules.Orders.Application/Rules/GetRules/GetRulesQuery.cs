using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.Modules.Orders.Application.Rules.GetRules;

/// <summary>The rules that count now, each in words and as it is written.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetRulesQuery : IQuery<IReadOnlyList<ShopRuleResponse>>;

/// <param name="Problem">Why it does not count. Only if this version cannot read a rule of an earlier one.</param>
public sealed record ShopRuleResponse(string Key, string Name, string Sentence, JsonObject Value, string? Problem = null);

internal sealed class GetRulesQueryHandler(IConfigurationReader configuration, RuleText text, Currency currency) : IQueryHandler<GetRulesQuery, IReadOnlyList<ShopRuleResponse>>
{
    public async Task<Result<IReadOnlyList<ShopRuleResponse>>> HandleAsync(GetRulesQuery query, CancellationToken ct)
    {
        var items = await configuration.GetItemsAsync(RulesSection.SectionName, ct);
        var rules = items.Select(i => RuleFile.Read(i.Key, i.Value, currency, [])).OfType<ShopRule>().OrderBy(r => r.Position).ThenBy(r => r.Key, StringComparer.Ordinal).ToList();
        var words = await text.SayAsync(rules, ct);
        var readable = rules.ConvertAll(r => new ShopRuleResponse(r.Key, r.Name, words[r.Key].Whole, RuleFile.Write(r)));
        return items.Where(i => !words.ContainsKey(i.Key)).Select(i =>
        {
            var problems = new List<(string Field, string Message)>();
            RuleFile.Read(i.Key, i.Value, currency, problems);
            return new ShopRuleResponse(i.Key, i.Value["name"]?.ToString() ?? i.Key, "", i.Value, string.Join(" ", problems.Select(p => p.Message)));
        }).Concat(readable).ToList();
    }
}
