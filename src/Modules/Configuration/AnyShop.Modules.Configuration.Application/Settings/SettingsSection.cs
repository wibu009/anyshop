using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain;

namespace AnyShop.Modules.Configuration.Application.Settings;

/// <summary>What a shop decides for itself. The settings are registered by the modules that use them.</summary>
internal sealed class SettingsSection(IEnumerable<SettingDefinition> settings) : IConfigurationSection
{
    private const string SectionName = "settings";
    private const string ValueField = "value";

    public string Name => SectionName;

    public string Description => "How the shop works. The key is the setting: "
        + string.Join("; ", settings.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s =>
            $"{s.Key} ({s.Description} The value is {s.Requirement}, {Show(s.DefaultJson)} by default.)"));

    public JsonObject ItemSchema => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject { [ValueField] = new JsonObject { ["type"] = new JsonArray("boolean", "number", "string") } },
        ["required"] = new JsonArray(ValueField),
        ["additionalProperties"] = false,
    };

    public static JsonNode? Value(ConfigurationSnapshot snapshot, SettingDefinition setting) =>
        snapshot.Items(SectionName).GetValueOrDefault(setting.Key)?[ValueField];

    public Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, JsonObject>>(ReadOnlyDictionary<string, JsonObject>.Empty);

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        foreach (var (key, item) in items)
        {
            if (settings.FirstOrDefault(s => s.Key == key) is not { } setting)
            {
                problems.Add(new ConfigurationProblem(Name, key, "", $"There is no setting \"{key}\"."));
            }
            else if (item.Count != 1 || !setting.Accepts(item[ValueField]))
            {
                problems.Add(new ConfigurationProblem(Name, key, ValueField,
                    $"The setting \"{setting.Name}\" needs exactly one field: {ValueField}, {setting.Requirement}."));
            }
        }

        return Task.FromResult<IReadOnlyList<ConfigurationProblem>>(problems);
    }

    public Task<ItemDescription> DescribeAsync(string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        var setting = settings.FirstOrDefault(s => s.Key == key);
        return Task.FromResult(new ItemDescription(
            $"Setting \"{setting?.Name ?? key}\"", [new DescriptionLine("Value", State(before), State(after))], []));

        string? State(JsonObject? item) =>
            item is null ? setting is null ? null : $"{Show(setting.DefaultJson)} by default"
            : setting is not null && setting.Accepts(item[ValueField]) ? Show(item[ValueField]!)
            : "Not readable";
    }

    public Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetiredKey>>([]);

    /// <summary>Nothing to copy: settings are read from the published version.</summary>
    public Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct) => Task.CompletedTask;

    private static string Show(JsonNode value) => value.GetValueKind() switch
    {
        JsonValueKind.True => "Yes",
        JsonValueKind.False => "No",
        JsonValueKind.String => value.GetValue<string>() is { Length: > 0 } text ? text : "Empty",
        _ => value.ToJsonString(),
    };
}
