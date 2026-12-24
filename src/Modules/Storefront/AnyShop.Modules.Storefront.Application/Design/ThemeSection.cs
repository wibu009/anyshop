using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Design;

/// <summary>The look of the web shop as a part of the configuration. There is one item, with the key <c>theme</c>.</summary>
internal sealed class ThemeSection(IMediaLibrary media) : IConfigurationSection
{
    public const string SectionName = "theme";

    public string Name => SectionName;

    public string Description => "The look of the web shop: colors, fonts, shapes, layout and motion. There is one item with the key \"theme\". "
        + "Every field can be left out and then has its default. Text must be readable on its background: keep a contrast of at least 4.5.";

    public JsonObject ItemSchema => FieldSet.SchemaOf(ThemeDefinition.Fields);

    public Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, JsonObject>>(ReadOnlyDictionary<string, JsonObject>.Empty);

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => Task.CompletedTask;

    public async Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        foreach (var (key, theme) in items)
        {
            if (key != SectionName)
            {
                problems.Add(new ConfigurationProblem(Name, key, "", $"There is only one theme, with the key \"{SectionName}\"."));
                continue;
            }

            problems.AddRange(FieldSet.Check(ThemeDefinition.Fields, theme).Select(p => new ConfigurationProblem(Name, key, p.Field, p.Message)));
            if (!await media.ExistAsync([.. FieldSet.Images(ThemeDefinition.Fields, theme)], ct))
            {
                problems.Add(new ConfigurationProblem(Name, key, "logo", "The logo is not in the media library."));
            }
        }

        return problems;
    }

    public Task<ItemDescription> DescribeAsync(string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        var (old, current) = (Complete(before), Complete(after));
        if (old is null || current is null)
        {
            return Task.FromResult(new ItemDescription("Look of the web shop", [], []));
        }

        return Task.FromResult(new ItemDescription("Look of the web shop",
            [.. ThemeDefinition.Fields.Where(f => !JsonNode.DeepEquals(old[f.Key], current[f.Key]))
                .Select(f => new DescriptionLine($"{f.Group}: {f.Name}", DesignText.Show(f, old[f.Key]), DesignText.Show(f, current[f.Key])))], [.. FindUnreadable(current)]));
    }

    /// <summary>Texts that people can hardly read.</summary>
    /// <param name="theme">Complete, with all defaults.</param>
    internal static IEnumerable<string> FindUnreadable(JsonObject theme)
    {
        return ThemeDefinition.Pairs
            .Select(p => (p.Text, p.Background, Contrast: Contrast.Between(theme[p.Text]!.ToString(), theme[p.Background]!.ToString())))
            .Where(p => p.Contrast < Contrast.Readable)
            .Select(p => $"\"{NameOf(p.Text)}\" is hard to read on \"{NameOf(p.Background)}\": the contrast is {p.Contrast.ToString("0.0", CultureInfo.InvariantCulture)}, and people need {Contrast.Readable.ToString("0.0", CultureInfo.InvariantCulture)}.");

        static string NameOf(string field) => ThemeDefinition.Fields.Single(f => f.Key == field).Name;
    }

    public Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetiredKey>>([]);

    /// <summary>Nothing to copy: the theme is read from the published version.</summary>
    public Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct) => Task.CompletedTask;

    /// <returns>Null if the theme is broken.</returns>
    public static JsonObject? Complete(JsonObject? theme) =>
        FieldSet.Check(ThemeDefinition.Fields, theme ?? []).Any() ? null : FieldSet.Complete(ThemeDefinition.Fields, theme ?? []);
}
