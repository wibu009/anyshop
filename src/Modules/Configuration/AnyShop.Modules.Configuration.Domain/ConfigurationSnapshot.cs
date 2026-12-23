using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Domain;

/// <summary>The complete configuration at one moment: items by section and key. Never changes once created.</summary>
public sealed class ConfigurationSnapshot
{
    private readonly SortedDictionary<string, SortedDictionary<string, JsonObject>> _sections = new(StringComparer.Ordinal);

    private ConfigurationSnapshot()
    {
    }

    public static ConfigurationSnapshot Create(IEnumerable<(string Section, IReadOnlyDictionary<string, JsonObject> Items)> sections)
    {
        var snapshot = new ConfigurationSnapshot();
        foreach (var (section, items) in sections)
        {
            foreach (var (key, value) in items)
            {
                snapshot.Set(section, key, value);
            }
        }

        return snapshot;
    }

    public static ConfigurationSnapshot FromJson(JsonObject json) =>
        Create(json.Select(section => (section.Key,
            (IReadOnlyDictionary<string, JsonObject>)section.Value!.AsObject().ToDictionary(item => item.Key, item => item.Value!.AsObject()))));

    public JsonObject ToJson() =>
        new(_sections.Select(section => KeyValuePair.Create(section.Key, (JsonNode?)new JsonObject(
            section.Value.Select(item => KeyValuePair.Create(item.Key, (JsonNode?)item.Value.DeepClone()))))));

    public IReadOnlyDictionary<string, JsonObject> Items(string section) =>
        _sections.TryGetValue(section, out var items) ? items : ReadOnlyDictionary<string, JsonObject>.Empty;

    /// <summary>The configuration after the changes. This one stays as it is.</summary>
    public ConfigurationSnapshot With(IEnumerable<ConfigurationChange> changes)
    {
        var result = Create(_sections.Select(s => (s.Key, (IReadOnlyDictionary<string, JsonObject>)s.Value)));
        foreach (var change in changes)
        {
            if (change.Value is not null)
            {
                result.Set(change.Section, change.Key, change.Value);
            }
            else if (result._sections.TryGetValue(change.Section, out var items))
            {
                items.Remove(change.Key);
            }
        }

        return result;
    }

    public IReadOnlyList<ItemDifference> DifferencesTo(ConfigurationSnapshot later)
    {
        var differences = new List<ItemDifference>();
        foreach (var section in _sections.Keys.Union(later._sections.Keys).Order(StringComparer.Ordinal))
        {
            var (before, after) = (Items(section), later.Items(section));
            foreach (var key in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
            {
                var (old, current) = (before.GetValueOrDefault(key), after.GetValueOrDefault(key));
                if (!JsonNode.DeepEquals(old, current))
                {
                    var kind = old is null ? DifferenceKind.Added : current is null ? DifferenceKind.Removed : DifferenceKind.Changed;
                    differences.Add(new ItemDifference(section, key, kind, old, current));
                }
            }
        }

        return differences;
    }

    private void Set(string section, string key, JsonObject value)
    {
        if (!_sections.TryGetValue(section, out var items))
        {
            _sections[section] = items = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
        }

        items[key] = value.DeepClone().AsObject();
    }
}
