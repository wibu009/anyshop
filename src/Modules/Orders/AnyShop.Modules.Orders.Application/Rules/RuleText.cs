using System.Globalization;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.Modules.Orders.Application.Rules;

/// <summary>Says a rule in words, from the same reading that the shop uses when it sells.</summary>
internal sealed class RuleText(ICatalog catalog, IConfigurationReader configuration, Currency currency)
{
    private const string ProductTypes = "productTypes";

    public async Task<IReadOnlyDictionary<string, RuleSentence>> SayAsync(IReadOnlyCollection<ShopRule> rules, CancellationToken ct)
    {
        var goods = rules.SelectMany(r => r.If.Select(c => c.Of).Append(r.Then.Of)).ToList();
        var names = await catalog.GetProductNamesAsync([.. goods.Select(g => g.ProductId).OfType<Guid>().Distinct()], ct);
        var kinds = await configuration.GetItemsAsync(ProductTypes, ct);
        return rules.ToDictionary(r => r.Key, r => new RuleSentence(When(r), string.Join(" and ", r.If.Select(Condition)), Effect(r)));

        string Of(RuleGoods of) => of.ProductId is { } id ? names.GetValueOrDefault(id, "a product that does not exist")
            : of.Kind is { } kind ? $"“{kinds.GetValueOrDefault(kind)?["name"] ?? kind}”" : "";

        string Condition(RuleCondition c)
        {
            var goods = Of(c.Of);
            var number = (c.AtLeast, c.AtMost) switch
            {
                ({ } least, { } most) when least == most => $"exactly {Number(least)}",
                ({ } least, { } most) => $"{Number(least)} to {Number(most)}",
                ({ } least, _) => $"at least {Number(least)}",
                (_, { } most) => $"at most {Number(most)}",
                _ => "any number of",
            };
            var isOne = c.AtLeast == 1 && c.AtMost is null or 1;
            var pieces = $"{(isOne ? "is" : "are")} {number} {(isOne ? "piece" : "pieces")}";
            return c.What switch
            {
                RuleFact.Amount => goods.Length == 0 ? $"the goods cost {number} {currency.Code}" : $"{goods} costs {number} {currency.Code} together",
                RuleFact.Pieces => goods.Length == 0 ? $"there {pieces}" : $"there {pieces} of {goods}",
                _ => goods.Length == 0 ? $"there are {number} different products" : $"there are {number} different products of {goods}",
            };
        }

        string Effect(ShopRule rule)
        {
            var goods = Of(rule.Then.Of) is { Length: > 0 } some ? some : "everything";
            var what = rule.Then.Do switch
            {
                RuleAction.Percent => $"{Number(rule.Then.Percent!.Value)}% off {goods}",
                RuleAction.Amount => $"{Number(rule.Then.Amount!.Value)} {currency.Code} off {goods}",
                RuleAction.CheapestFree => goods == "everything" ? $"of every {rule.Then.Every} pieces, the cheapest one is free" : $"of every {rule.Then.Every} pieces of {goods}, the cheapest one is free",
                RuleAction.FreeDelivery => "the delivery is free",
                RuleAction.Refuse => $"do not sell it, and say “{rule.Then.Text}”",
                RuleAction.Confirm => $"ask to confirm “{rule.Then.Text}”",
                _ => $"show “{rule.Then.Text}”",
            };
            return rule.IsAlone && rule.Then.IsDiscount ? $"{what}, not together with other rules" : what;
        }
    }

    private static string When(ShopRule rule)
    {
        var parts = new List<string> { rule.Where switch { RulePlace.Counter => "At the counter", RulePlace.Web => "In the web shop", _ => "Everywhere" } };
        if (rule.Coupon is { } coupon)
        {
            parts.Add($"with the code {coupon.Code}");
            parts.Add((coupon.MostUses, coupon.MostPerCustomer) switch
            {
                ({ } all, { } each) => $"for {Orders(all)} and {each} of one customer",
                ({ } all, _) => $"for {Orders(all)}",
                (_, { } each) => $"for {Orders(each)} of one customer",
                _ => "",
            });
        }

        if (rule.Days.Count > 0)
        {
            parts.Add($"on {string.Join(", ", rule.Days.Select(d => CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedDayName(d)))}");
        }

        parts.Add((rule.After, rule.Before) switch
        {
            ({ } after, { } before) => $"from {after:HH\\:mm} to {before:HH\\:mm}",
            ({ } after, _) => $"after {after:HH\\:mm}",
            (_, { } before) => $"before {before:HH\\:mm}",
            _ => "",
        });
        parts.Add((rule.From, rule.To) switch
        {
            ({ } from, { } to) => $"{Day(from)} to {Day(to)}",
            ({ } from, _) => $"beginning on {Day(from)}",
            (_, { } to) => $"until {Day(to)}",
            _ => "",
        });
        return string.Join(", ", parts.Where(p => p.Length > 0));
    }

    private static string Orders(int count) => count == 1 ? "1 order" : $"{count.ToString(CultureInfo.InvariantCulture)} orders";

    private static string Day(DateOnly day) => day.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    private static string Number(decimal value) => value.ToString("#,0.######", CultureInfo.InvariantCulture);
}

/// <param name="If">Empty for every sale.</param>
public sealed record RuleSentence(string When, string If, string Then)
{
    public string Whole => (If.Length == 0 ? $"{When}: {Then}" : $"{When}: if {If}, {Then}") + (Then.EndsWith(".”", StringComparison.Ordinal) ? "" : ".");
}
