using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.Modules.Orders.Application.Rules;

/// <summary>A rule as it is written in the configuration, and the only place that reads one.</summary>
public static class RuleFile
{
    private const int MostText = 200;

    /// <summary>Unknown fields are mistakes, so nobody believes in a condition that does not exist.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false, NumberHandling = JsonNumberHandling.Strict, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private static readonly IReadOnlyList<(string Key, DayOfWeek Day)> Week =
    [
        ("mon", DayOfWeek.Monday), ("tue", DayOfWeek.Tuesday), ("wed", DayOfWeek.Wednesday), ("thu", DayOfWeek.Thursday), ("fri", DayOfWeek.Friday),
        ("sat", DayOfWeek.Saturday), ("sun", DayOfWeek.Sunday),
    ];

    /// <summary>Null, with the reasons, if something is wrong.</summary>
    public static ShopRule? Read(string key, JsonObject item, Currency currency, List<(string Field, string Message)> problems)
    {
        RuleItem rule;
        try
        {
            rule = item.Deserialize<RuleItem>(Options)!;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            // The path says where, and the rest of the message is about .NET.
            problems.Add(((e as JsonException)?.Path?.TrimStart('$', '.') ?? "", "This is not a rule: a field is unknown, or its value has the wrong kind."));
            return null;
        }

        var before = problems.Count;
        Check(rule.Name?.Trim() is { Length: > 0 and <= 80 }, "name", "Give the rule a name of at most 80 characters.");
        var (from, to) = (Day(rule.From, "from"), Day(rule.To, "to"));
        Check(from is null || to is null || from <= to, "to", "The last day is before the first one.");
        var (after, until) = (Time(rule.After, "after"), Time(rule.Before, "before"));
        Check(after is null || after != until, "before", "The time ends when it begins. Leave both empty for the whole day.");
        var days = rule.Days ?? [];
        Check(days.All(d => Week.Any(w => w.Key == d)) && days.Distinct().Count() == days.Count, "days", "The days are mon, tue, wed, thu, fri, sat and sun, each once.");
        Check(rule.Position is >= 0 and <= 1000, "position", "The position is a number from 0 to 1000.");
        var conditions = rule.If ?? [];
        Check(conditions.Count <= 5, "if", "A rule has at most 5 conditions.");
        foreach (var (i, c) in conditions.Index())
        {
            if (c?.What is null)
            {
                problems.Add(($"if/{i}", "Say what the condition is about: amount, pieces or products."));
                continue;
            }

            CheckGoods(c.Kind, c.Product, $"if/{i}");
            Check(c.AtLeast is not null || c.AtMost is not null, $"if/{i}", "Say how much it has to be, at least or at most.");
            Check(IsNumber(c.AtLeast) && IsNumber(c.AtMost), $"if/{i}", "A number has to be 0 or more, with at most 12 digits and 6 decimal places.");
            Check(c.AtLeast is null || c.AtMost is null || c.AtLeast <= c.AtMost, $"if/{i}", "The smallest number is larger than the largest one.");
        }

        Check(rule.Then is not null, "then", "Say what happens.");
        if (rule.Then is { } then)
        {
            CheckGoods(then.Kind, then.Product, "then");
            CheckEffect(then);
        }

        var code = RuleCoupon.Read(rule.Code);
        Check(rule.Code is null || code is not null, "code", "A code has 3 to 30 letters from A to Z, digits and hyphens.");
        Check(rule.Uses is null or (>= 1 and <= 1_000_000), "uses", "A code can be used at least once. Leave the number out for no limit.");
        Check(rule.UsesPerCustomer is null or (>= 1 and <= 1_000_000), "usesPerCustomer", "A code can be used at least once. Leave the number out for no limit.");
        Check(rule.Code is not null || (rule.Uses is null && rule.UsesPerCustomer is null), "uses", "Only a code has a limit.");
        Check(rule.Code is null || rule.Then?.Do is null or RuleAction.Percent or RuleAction.Amount or RuleAction.CheapestFree or RuleAction.FreeDelivery, "code", "A code can only make something cheaper or free.");
        Check(rule.Code is null || rule.Then?.Do != RuleAction.FreeDelivery || rule.Where == RulePlace.Web, "where", "A code for a free delivery only counts in the web shop. Choose the web shop.");
        return problems.Count > before ? null : new ShopRule(key, rule.Name!.Trim(), rule.Where, from, to, [.. days.Select(d => Week.Single(w => w.Key == d).Day)], after, until,
            [.. conditions.Select(c => new RuleCondition(c!.What!.Value, new RuleGoods(c.Kind, c.Product), c.AtLeast, c.AtMost))],
            new RuleEffect(rule.Then!.Do!.Value, new RuleGoods(rule.Then.Kind, rule.Then.Product), rule.Then.Percent, rule.Then.Amount, rule.Then.Every, rule.Then.Text?.Trim()),
            rule.Alone, rule.Position) { Coupon = code is null ? null : new RuleCoupon(code, rule.Uses, rule.UsesPerCustomer) };

        void Check(bool isRight, string field, string message)
        {
            if (!isRight)
            {
                problems.Add((field, message));
            }
        }

        void CheckGoods(string? kind, Guid? product, string field)
        {
            Check(kind is null || product is null, field, "Choose one product or one kind of product, not both.");
            Check(kind is null || kind.Length > 0, field, "Name the kind of product, or leave it out for all goods.");
        }

        // More than that, a till without a connection cannot read.
        static bool IsNumber(decimal? value) => value is null || (value is >= 0 and < 1_000_000_000_000m && decimal.Round(value.Value, 6) == value);

        void CheckEffect(EffectItem e)
        {
            Check(e.Do is not null, "then/do", "Say what happens.");
            Check(e.Do == RuleAction.Percent ? e.Percent is > 0 and <= 100 && decimal.Round(e.Percent.Value, 2) == e.Percent : e.Percent is null, "then/percent",
                "A percentage is more than 0 and at most 100, with at most 2 decimal places. Only \"percent\" has one.");
            Check(e.Do == RuleAction.Amount ? e.Amount is > 0 and <= 1_000_000_000_000m && currency.Round(e.Amount.Value) == e.Amount : e.Amount is null, "then/amount",
                "An amount is more than 0, as the currency writes it. Only \"amount\" has one.");
            Check(e.Do == RuleAction.CheapestFree ? e.Every is >= 2 and <= 1000 : e.Every is null, "then/every", "One of 2 to 1000 pieces can be free. Only \"cheapestFree\" has this number.");
            var needsText = e.Do is RuleAction.Refuse or RuleAction.Confirm or RuleAction.Remind;
            Check(needsText ? e.Text?.Trim() is { Length: > 0 and <= MostText } : e.Text is null, "then/text",
                $"Write what people read, at most {MostText} characters. Only \"refuse\", \"confirm\" and \"remind\" have a text.");
            Check(e.Do is RuleAction.Percent or RuleAction.Amount or RuleAction.CheapestFree || (e.Kind is null && e.Product is null), "then", "Only a discount is for certain products. Use a condition instead.");
            Check(!rule.Alone || e.Do is RuleAction.Percent or RuleAction.Amount or RuleAction.CheapestFree, "alone", "Only a discount can stand alone.");
            Check(e.Do != RuleAction.FreeDelivery || rule.Where != RulePlace.Counter, "where", "The counter delivers nothing. Choose the web shop.");
        }

        DateOnly? Day(string? text, string field)
        {
            var isDay = DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day);
            Check(text is null || isDay, field, "A day looks like 2026-12-24.");
            return isDay ? day : null;
        }

        TimeOnly? Time(string? text, string field)
        {
            var isTime = TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time);
            Check(text is null || isTime, field, "A time looks like 18:30.");
            return isTime ? time : null;
        }
    }

    /// <summary>Writes a rule in the one form that a till without a connection knows: no empty fields, and every name as in the schema.</summary>
    public static JsonObject Write(ShopRule rule)
    {
        static JsonNode Name<T>(T value) where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
        static void Goods(JsonObject item, RuleGoods of)
        {
            Put(item, "kind", of.Kind);
            Put(item, "product", of.ProductId?.ToString());
        }

        static void Put(JsonObject item, string field, JsonNode? value)
        {
            if (value is not null)
            {
                item[field] = value;
            }
        }

        var then = new JsonObject { ["do"] = Name(rule.Then.Do) };
        Goods(then, rule.Then.Of);
        Put(then, "percent", rule.Then.Percent);
        Put(then, "amount", rule.Then.Amount);
        Put(then, "every", rule.Then.Every);
        Put(then, "text", rule.Then.Text);
        var result = new JsonObject { ["name"] = rule.Name, ["where"] = Name(rule.Where), ["then"] = then };
        Put(result, "from", rule.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Put(result, "to", rule.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Put(result, "after", rule.After?.ToString("HH:mm", CultureInfo.InvariantCulture));
        Put(result, "before", rule.Before?.ToString("HH:mm", CultureInfo.InvariantCulture));
        if (rule.Days.Count > 0)
        {
            result["days"] = new JsonArray([.. rule.Days.Select(d => JsonValue.Create(Week.Single(w => w.Day == d).Key))]);
        }

        if (rule.If.Count > 0)
        {
            result["if"] = new JsonArray([.. rule.If.Select(c =>
            {
                var condition = new JsonObject { ["what"] = Name(c.What) };
                Goods(condition, c.Of);
                Put(condition, "atLeast", c.AtLeast);
                Put(condition, "atMost", c.AtMost);
                return condition;
            })]);
        }

        Put(result, "alone", rule.IsAlone ? true : null);
        Put(result, "position", rule.Position == 0 ? null : rule.Position);
        Put(result, "code", rule.Coupon?.Code);
        Put(result, "uses", rule.Coupon?.MostUses);
        Put(result, "usesPerCustomer", rule.Coupon?.MostPerCustomer);
        return result;
    }

    public static JsonObject Schema()
    {
        JsonObject Text(string description) => new() { ["type"] = "string", ["description"] = description };
        JsonObject Number(string description) => new() { ["type"] = "number", ["description"] = description };
        JsonObject One(string description, params string[] values) => new() { ["type"] = "string", ["enum"] = new JsonArray([.. values.Select(v => JsonValue.Create(v))]), ["description"] = description };
        var kind = Text("Only products of this type: the key of a product type.");
        var product = Text("Only this product: its ID.");
        return new JsonObject
        {
            ["type"] = "object",
            ["required"] = new JsonArray("name", "then"),
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["name"] = Text("Customers read it on the receipt, so write it for them."),
                ["where"] = One("everywhere by default", "everywhere", "counter", "web"),
                ["from"] = Text("The first day, such as 2026-12-01. Leave it out to begin at once."),
                ["to"] = Text("The last day."),
                ["days"] = new JsonObject { ["type"] = "array", ["items"] = One("", [.. Week.Select(w => w.Key)]), ["description"] = "Leave it out for every day." },
                ["after"] = Text("From this time of the day on, such as 14:00."),
                ["before"] = Text("Until this time. If it is earlier than \"after\", the rule counts over midnight, and the night belongs to the day on which it began."),
                ["if"] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "All of them have to be true. Leave it out for every sale.",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["required"] = new JsonArray("what"),
                        ["additionalProperties"] = false,
                        ["properties"] = new JsonObject
                        {
                            ["what"] = One("amount: the price before discounts. pieces: how many. products: how many different ones.", "amount", "pieces", "products"),
                            ["kind"] = kind.DeepClone(), ["product"] = product.DeepClone(), ["atLeast"] = Number("Or more."), ["atMost"] = Number("Or less."),
                        },
                    },
                },
                ["then"] = new JsonObject
                {
                    ["type"] = "object",
                    ["required"] = new JsonArray("do"),
                    ["additionalProperties"] = false,
                    ["properties"] = new JsonObject
                    {
                        ["do"] = One("percent and amount: so much less. cheapestFree: of every so many pieces, the cheapest one is free. freeDelivery. refuse: the shop does not sell it. "
                            + "confirm: the cashier or the customer has to confirm the text. remind: they only read it.",
                            "percent", "amount", "cheapestFree", "freeDelivery", "refuse", "confirm", "remind"),
                        ["kind"] = kind, ["product"] = product, ["percent"] = Number("For percent."), ["amount"] = Number("For amount: for all these goods together."),
                        ["every"] = Number("For cheapestFree: 3 means that one of three pieces is free."), ["text"] = Text("For refuse, confirm and remind."),
                    },
                },
                ["alone"] = new JsonObject { ["type"] = "boolean", ["description"] = "The discount does not come on top of others. The customer gets whatever is better." },
                ["position"] = Number("Rules with a lower number come first."),
                ["code"] = Text("Only customers who enter this code get it, such as SUMMER10. 3 to 30 letters, digits and hyphens. A code can only make something cheaper or free."),
                ["uses"] = Number("How many orders can use the code. Leave it out for no limit."),
                ["usesPerCustomer"] = Number("How many orders of one phone number can use the code."),
            },
        };
    }

    private sealed record RuleItem(
        string? Name, RulePlace Where, string? From, string? To, List<string>? Days, string? After, string? Before, List<ConditionItem?>? If, EffectItem? Then, bool Alone, int Position, string? Code = null, int? Uses = null, int? UsesPerCustomer = null);

    private sealed record ConditionItem(RuleFact? What, string? Kind, Guid? Product, decimal? AtLeast, decimal? AtMost);

    private sealed record EffectItem(RuleAction? Do, string? Kind, Guid? Product, decimal? Percent, decimal? Amount, int? Every, string? Text);
}
