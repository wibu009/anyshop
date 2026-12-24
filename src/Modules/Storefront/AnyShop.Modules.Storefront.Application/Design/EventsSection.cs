using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Design;

/// <summary>The events of the year as a part of the configuration. A person approves them once, and the clock does the rest.</summary>
internal sealed class EventsSection(IMediaLibrary media, ISettings settings, IConfigurationReader configuration, ICatalog catalog) : IConfigurationSection
{
    public const string SectionName = "events";

    public string Name => SectionName;

    public string Description => "Events of the year, such as a holiday or a sale. While one lasts, its look lies over the normal theme, and its start page replaces the normal one. It can also lower prices. "
        + "Then the shop looks like before by itself. Only one event can happen at a time. The theme of an event only needs the values that are different.";

    public JsonObject ItemSchema
    {
        get
        {
            var schema = FieldSet.SchemaOf(EventDefinition.Fields);
            schema["properties"]![EventDefinition.ThemeField] = FieldSet.SchemaOf(ThemeDefinition.Fields);
            schema["properties"]![EventDefinition.HomeField] = PagesSection.PageSchema;
            schema["required"] = new JsonArray("name", "from", "to");
            return schema;
        }
    }

    public Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, JsonObject>>(ReadOnlyDictionary<string, JsonObject>.Empty);

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => Task.CompletedTask;

    public async Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = items.SelectMany(e => EventDefinition.Check(e.Key, e.Value).Select(p => new ConfigurationProblem(Name, e.Key, p.Field, p.Message))).ToList();
        if (items.Count > EventDefinition.MaxEvents)
        {
            problems.Add(new ConfigurationProblem(Name, "", "", $"There can be at most {EventDefinition.MaxEvents} events. Remove old ones."));
        }

        problems.AddRange(EventDefinition.FindOverlaps(items).Select(o => new ConfigurationProblem(Name, o.Key, "from",
            $"The event \"{o.Key}\" starts before \"{o.Other}\" has ended. Only one event can happen at a time.")));
        var names = await catalog.GetProductNamesAsync([.. items.Values.SelectMany(EventDefinition.Products).Distinct()], ct);
        foreach (var (key, item) in items)
        {
            if (EventDefinition.Products(item).Any(id => !names.ContainsKey(id)))
            {
                problems.Add(new ConfigurationProblem(Name, key, EventDefinition.PricesField, $"The event \"{key}\" makes a product cheaper that does not exist."));
            }

            if (!await media.ExistAsync([.. EventDefinition.Images(item).Distinct()], ct))
            {
                problems.Add(new ConfigurationProblem(Name, key, "", $"The event \"{key}\" uses a picture that is not in the media library."));
            }
        }

        return problems;
    }

    public async Task<ItemDescription> DescribeAsync(string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        if (IsBroken(before) || IsBroken(after))
        {
            return new ItemDescription($"Event \"{key}\"", [], []);
        }

        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var names = await catalog.GetProductNamesAsync([.. new[] { before, after }.OfType<JsonObject>().SelectMany(EventDefinition.Products).Distinct()], ct);
        var (old, current) = (Lines(before), Lines(after));
        var lines = old.Keys.Union(current.Keys).Where(label => old.GetValueOrDefault(label) != current.GetValueOrDefault(label))
            .Select(label => new DescriptionLine(label, old.GetValueOrDefault(label), current.GetValueOrDefault(label))).ToList();
        var warnings = new List<string>();
        if (after?[EventDefinition.ThemeField] is JsonObject)
        {
            // The normal look can change before the event, so this is only how it is today.
            var normal = (await configuration.GetItemsAsync(ThemeSection.SectionName, ct)).GetValueOrDefault(ThemeSection.SectionName);
            warnings.AddRange(ThemeSection.FindUnreadable(ThemeSection.Complete(EventDefinition.Dress(normal, after)) ?? ThemeSection.Complete(null)!));
        }

        return new ItemDescription($"Event \"{(after ?? before)!["name"]}\"", lines, warnings);

        bool IsBroken(JsonObject? item) => item is not null && EventDefinition.Check(key, item).Any();

        Dictionary<string, string?> Lines(JsonObject? item)
        {
            var result = new Dictionary<string, string?>();
            if (item is null)
            {
                return result;
            }

            var (from, to) = EventDefinition.FindWindow(item)!.Value;
            (result["Name"], result["Starts"], result["Ends"]) = (item["name"]!.ToString(), Show(from), Show(to));
            var own = EventDefinition.CompleteOwn(item);
            if (own[EventDefinition.PricesField]!.AsArray() is { Count: > 0 } prices)
            {
                result["Lower prices"] = string.Join("; ", prices.Select(offer =>
                    $"{offer!["percent"]}% less for {(Guid.TryParse(offer["product"]!.ToString(), out var id) ? names.GetValueOrDefault(id) ?? "a product that does not exist" : offer["kind"]!.ToString() is { Length: > 0 } kind ? $"all products of the type \"{kind}\"" : "everything")}"));
                result["Where the prices are lower"] = DesignText.Show(EventDefinition.Fields.Single(f => f.Key == EventDefinition.WhereField), own[EventDefinition.WhereField]);
            }

            foreach (var (field, value) in item[EventDefinition.ThemeField] as JsonObject ?? [])
            {
                var definition = ThemeDefinition.Fields.Single(f => f.Key == field);
                result[$"{definition.Group}: {definition.Name}"] = DesignText.Show(definition, value);
            }

            if (item[EventDefinition.HomeField] is JsonObject home)
            {
                foreach (var (index, block) in PageDefinition.Complete(home)[PageDefinition.BlocksField]!.AsArray().Index())
                {
                    result[$"Start page, block {index + 1}"] = PagesSection.DescribeBlock(block!.AsObject());
                }
            }

            return result;
        }

        string Show(DateTimeOffset moment) =>
            $"{TimeZoneInfo.ConvertTime(moment, calendar.Zone).ToString("ddd, MMM d, yyyy, HH:mm", CultureInfo.InvariantCulture)} ({calendar.Zone.Id})";
    }

    public Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetiredKey>>([]);

    /// <summary>Nothing to copy: events are read from the published version.</summary>
    public Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct) => Task.CompletedTask;
}
