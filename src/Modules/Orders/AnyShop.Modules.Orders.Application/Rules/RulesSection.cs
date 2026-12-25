using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Rules;

/// <summary>The rules that a shop makes itself, as a part of the configuration. So they have drafts, approval, versions and a way back.</summary>
internal sealed class RulesSection(RuleText text, ICatalog catalog, IConfigurationReader configuration, IReadDb db, Currency currency) : IConfigurationSection
{
    public const string SectionName = "rules";
    private const int MostRules = 100;

    public string Name => SectionName;

    public string Description => "The shop's own rules for selling: when a sale happens at a place and time, if something is true about its goods, then it gets cheaper, is refused, needs a "
        + "confirmation or shows a text. They count for new sales, and an order copies what they did.";

    public JsonObject ItemSchema => RuleFile.Schema();

    public Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, JsonObject>>(ReadOnlyDictionary<string, JsonObject>.Empty);

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => Task.CompletedTask;

    public async Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        if (items.Count > MostRules)
        {
            problems.Add(new ConfigurationProblem(Name, "", "", $"There can be at most {MostRules} rules. Remove old ones."));
        }

        var rules = new List<ShopRule>();
        foreach (var (key, item) in items)
        {
            var wrong = new List<(string Field, string Message)>();
            if (RuleFile.Read(key, item, currency, wrong) is { } rule)
            {
                rules.Add(rule);
            }

            problems.AddRange(wrong.Select(w => new ConfigurationProblem(Name, key, w.Field, w.Message)));
        }

        problems.AddRange(rules.Where(r => r.Coupon is not null).GroupBy(r => r.Coupon!.Code).SelectMany(g => g.Skip(1))
            .Select(r => new ConfigurationProblem(Name, r.Key, "code", "Another rule has this code already.")));
        var products = rules.ToDictionary(r => r.Key, r => r.If.Select(c => c.Of.ProductId).Append(r.Then.Of.ProductId).OfType<Guid>().ToList());
        var names = await catalog.GetProductNamesAsync([.. products.Values.SelectMany(p => p).Distinct()], ct);
        problems.AddRange(products.Where(p => p.Value.Any(id => !names.ContainsKey(id))).Select(p => new ConfigurationProblem(Name, p.Key, "", "The rule is about a product that does not exist.")));
        return problems;
    }

    public async Task<ItemDescription> DescribeAsync(string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        var (old, current) = (Read(before), Read(after));
        if ((old is null) != (before is null) || (current is null) != (after is null))
        {
            return new ItemDescription($"Rule \"{key}\"", [], []);
        }

        var (was, will) = (await SayAsync(old), await SayAsync(current));
        var warnings = new List<string>();
        if (current is not null)
        {
            var kinds = await configuration.GetItemsAsync("productTypes", ct);
            warnings.AddRange(current.If.Select(c => c.Of.Kind).Append(current.Then.Of.Kind).OfType<string>().Distinct().Where(k => !kinds.ContainsKey(k))
                .Select(k => $"The shop has no products of the type \"{k}\", so nothing in a sale can be one. Check the rule."));
            if (current.Then is { Do: RuleAction.Percent, Percent: >= 50 })
            {
                warnings.Add($"{current.Then.Percent}% is a lot. Check that this is not a typing mistake.");
            }

            if (current.Coupon?.Code is { } code && code != old?.Coupon?.Code && await db.Query<OrderRule>().CountAsync(r => r.Code == code, ct) is > 0 and var uses)
            {
                warnings.Add($"The code {code} was used {uses} times before, and these uses count for its limit. Choose a new code for a new offer.");
            }

            if (current is { Coupon: { MostUses: null, MostPerCustomer: null }, To: null })
            {
                warnings.Add("The code has no limit and no last day. Codes are passed on, so everybody can use it for as long as the rule exists.");
            }

            if (current.If.Count == 0 && current.Then.Do == RuleAction.Refuse)
            {
                warnings.Add("The rule has no condition, so it refuses every sale at that place and time.");
            }
        }

        return new ItemDescription($"Rule \"{(current ?? old)!.Name}\"", [.. new[]
        {
            new DescriptionLine("Name", old?.Name, current?.Name), new DescriptionLine("When", was?.When, will?.When), new DescriptionLine("If", If(was), If(will)),
            new DescriptionLine("Then", was?.Then, will?.Then), new DescriptionLine("Position", Position(old), Position(current)),
        }.Where(l => l.Before != l.After)], warnings);

        ShopRule? Read(JsonObject? item) => item is null ? null : RuleFile.Read(key, item, currency, []);

        async Task<RuleSentence?> SayAsync(ShopRule? rule) => rule is null ? null : (await text.SayAsync([rule], ct))[key];

        static string? Position(ShopRule? rule) => rule is null or { Position: 0 } ? null : rule.Position.ToString();

        static string? If(RuleSentence? sentence) => sentence is null ? null : sentence.If.Length == 0 ? "Every sale" : sentence.If;
    }

    public Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetiredKey>>([]);

    /// <summary>Nothing to copy: rules are read from the published version.</summary>
    public Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct) => Task.CompletedTask;
}
