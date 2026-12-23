using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain;

namespace AnyShop.Modules.Configuration.Application.Features;

/// <summary>Turns features on and off. The features themselves are registered by the modules that have them.</summary>
internal sealed class FeaturesSection(IEnumerable<FeatureDefinition> features) : IConfigurationSection
{
    public const string SectionName = "features";
    private const string Enabled = "enabled";

    public string Name => SectionName;

    public string Description => "Optional features. The key is the feature: "
        + string.Join("; ", features.Select(f => $"{f.Key} ({f.Description} {(f.EnabledByDefault ? "On" : "Off")} by default.)"));

    public JsonObject ItemSchema => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject { [Enabled] = new JsonObject { ["type"] = "boolean" } },
        ["required"] = new JsonArray(Enabled),
        ["additionalProperties"] = false,
    };

    public static bool IsEnabled(ConfigurationSnapshot snapshot, FeatureDefinition feature) =>
        snapshot.Items(SectionName).TryGetValue(feature.Key, out var item) ? item[Enabled]!.GetValue<bool>() : feature.EnabledByDefault;

    public Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, JsonObject>>(ReadOnlyDictionary<string, JsonObject>.Empty);

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        foreach (var (key, value) in items)
        {
            if (features.All(f => f.Key != key))
            {
                problems.Add(new ConfigurationProblem(Name, key, "", $"There is no feature \"{key}\"."));
            }

            if (value.Count != 1 || value[Enabled]?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
            {
                problems.Add(new ConfigurationProblem(Name, key, Enabled, $"The feature \"{key}\" needs exactly one field: {Enabled}, true or false."));
            }
        }

        return Task.FromResult<IReadOnlyList<ConfigurationProblem>>(problems);
    }

    public Task<ItemDescription> DescribeAsync(string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        var feature = features.FirstOrDefault(f => f.Key == key);
        return Task.FromResult(new ItemDescription($"Feature \"{feature?.Name ?? key}\"", [new DescriptionLine("State", State(before), State(after))], []));

        string State(JsonObject? item) =>
            item is null ? $"{(feature?.EnabledByDefault == true ? "On" : "Off")} by default"
            : item[Enabled]?.GetValueKind() switch { JsonValueKind.True => "On", JsonValueKind.False => "Off", _ => "Not readable" };
    }

    public Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetiredKey>>([]);

    /// <summary>Nothing to copy: features are read from the published version.</summary>
    public Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct) => Task.CompletedTask;
}
