using System.Globalization;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Storefront.Domain.Design;

/// <summary>
/// Another look for some time, such as the weeks before the Lunar New Year. It lies over the normal look and start page
/// and changes nothing in them, so the shop goes back by itself.
/// </summary>
public static class EventDefinition
{
    public const string ThemeField = "theme";
    public const string HomeField = "home";
    public const string PricesField = "prices";
    public const string ForField = "for";
    public const string ForKind = "kind";
    public const string ForProduct = "product";
    public const string ForEverything = "everything";
    public const string WhereField = "where";
    public const string OnlyOnline = "online";
    public const int MaxEvents = 60;

    /// <summary>Longer than an open page waits before it asks again.</summary>
    private static readonly TimeSpan Soon = TimeSpan.FromHours(8);

    public static readonly IReadOnlyList<Field> Fields =
    [
        new TextField("name", "Name", "Event", "Only people who work here see it.", 80),
        new MomentField("from", "Starts", "Event", ""),
        new MomentField("to", "Ends", "Event", "From this moment on, the shop looks like before."),
        new ListField(PricesField, "Lower prices", "Sale", "For one product, a kind of product, or everything. If several fit, a product wins over its kind, and a kind over everything.", 100,
        [
            new ChoiceField(ForField, "What gets cheaper", "Sale", "", ForKind, [new(ForKind, "A kind of product"), new(ForProduct, "One product"), new(ForEverything, "Everything in the shop")]),
            new ProductTypeField(ForKind, "Kind of product", "Sale", "") { OnlyIf = new(ForField, [ForKind]) }, new ProductField(ForProduct, "Product", "Sale", "") { OnlyIf = new(ForField, [ForProduct]) },
            new NumberField("percent", "Cheaper by", "Sale", "", 10, 1, 90, 1, "%"),
        ]),
        new ChoiceField(WhereField, "Where the prices are lower", "Sale", "", "everywhere", [new("everywhere", "At the counter and in the web shop"), new(OnlyOnline, "Only in the web shop")]),
    ];

    public static IEnumerable<(string Field, string Message)> Check(string key, JsonObject item)
    {
        foreach (var problem in FieldSet.Check(Fields, Own(item)))
        {
            yield return problem;
        }

        if (string.IsNullOrWhiteSpace(Text(item, "name")))
        {
            yield return ("name", $"The event \"{key}\" needs a name.");
        }

        if (FindWindow(item) is not { } window)
        {
            yield return ("from", $"The event \"{key}\" needs a first and a last moment.");
        }
        else if (window.From >= window.To)
        {
            yield return ("to", $"The event \"{key}\" must end after it starts.");
        }

        // Somebody who forgot to choose must not make the whole shop cheaper.
        foreach (var (index, offer) in (item[PricesField] as JsonArray ?? []).Index())
        {
            var target = offer is JsonObject ? Text(offer.AsObject(), ForField) ?? ForKind : ForEverything;
            if (target != ForEverything && string.IsNullOrEmpty(Text(offer!.AsObject(), target)))
            {
                yield return ($"{PricesField}.{index}", $"Lower price {index + 1} of the event \"{key}\" does not say which {(target == ForKind ? "kind of product" : "product")} gets cheaper.");
            }
        }

        if (item[ThemeField] is { } theme)
        {
            foreach (var (field, message) in theme is JsonObject values ? FieldSet.Check(ThemeDefinition.Fields, values, $"{ThemeField}.") : [(ThemeField, "The look must be an object.")])
            {
                yield return (field, message);
            }
        }

        if (item[HomeField] is { } home)
        {
            foreach (var (field, message) in home is JsonObject page ? PageDefinition.Check(PageDefinition.HomeKey, page) : [("", "The start page must be an object.")])
            {
                yield return ($"{HomeField}.{field}", message);
            }
        }
    }

    /// <summary>Two events at the same time would leave open which one people see.</summary>
    public static IEnumerable<(string Key, string Other)> FindOverlaps(IReadOnlyDictionary<string, JsonObject> events)
    {
        var windows = events.Select(e => (e.Key, Window: FindWindow(e.Value))).Where(e => e.Window is { } w && w.From < w.To).OrderBy(e => e.Window!.Value.From).ToList();
        for (var i = 1; i < windows.Count; i++)
        {
            // The longest one so far can reach over several others.
            var before = windows.Take(i).MaxBy(w => w.Window!.Value.To);
            if (windows[i].Window!.Value.From < before.Window!.Value.To)
            {
                yield return (windows[i].Key, before.Key);
            }
        }
    }

    /// <summary>The event that people see at this moment. The first moment belongs to it, the last one does not.</summary>
    public static JsonObject? FindCurrent(IReadOnlyDictionary<string, JsonObject> events, DateTimeOffset now) =>
        events.Values.FirstOrDefault(e => FindWindow(e) is { } window && window.From <= now && now < window.To);

    /// <summary>When the shop looks different the next time.</summary>
    /// <returns>Null if that is far away. Nobody has to know yet, and an open page asks again before that.</returns>
    public static DateTimeOffset? FindNextChange(IReadOnlyDictionary<string, JsonObject> events, DateTimeOffset now) => events.Values
        .SelectMany(e => FindWindow(e) is { } window ? new DateTimeOffset?[] { window.From, window.To } : []).Where(moment => moment > now && moment < now + Soon).Min();

    /// <summary>The normal look with the values of the event over it.</summary>
    public static JsonObject Dress(JsonObject? theme, JsonObject? shopEvent)
    {
        var result = theme?.DeepClone().AsObject() ?? [];
        foreach (var (key, value) in shopEvent?[ThemeField] as JsonObject ?? [])
        {
            result[key] = value?.DeepClone();
        }

        return result;
    }

    public static IEnumerable<Guid> Images(JsonObject item) =>
        (item[ThemeField] is JsonObject theme ? FieldSet.Images(ThemeDefinition.Fields, theme) : []).Concat(item[HomeField] is JsonObject home ? PageDefinition.Images(home) : []);

    public static (DateTimeOffset From, DateTimeOffset To)? FindWindow(JsonObject item) =>
        FindMoment(Text(item, "from")) is { } from && FindMoment(Text(item, "to")) is { } to ? (from, to) : null;

    private static DateTimeOffset? FindMoment(string? text) =>
        DateTimeOffset.TryParseExact(text, MomentField.Format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment) ? moment : null;

    private static string? Text(JsonObject item, string field) => item[field] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    /// <summary>The fields of the event itself, with every default filled in. Only for an event that passed the check.</summary>
    public static JsonObject CompleteOwn(JsonObject item) => FieldSet.Complete(Fields, Own(item));

    /// <summary>The products that the event makes cheaper one by one.</summary>
    public static IEnumerable<Guid> Products(JsonObject item) =>
        (item[PricesField] as JsonArray ?? []).OfType<JsonObject>().Where(offer => Text(offer, ForField) == ForProduct).SelectMany(offer => Guid.TryParse(offer["product"]?.ToString(), out var id) ? new[] { id } : []);

    private static JsonObject Own(JsonObject item)
    {
        var own = item.DeepClone().AsObject();
        own.Remove(ThemeField);
        own.Remove(HomeField);
        return own;
    }
}
