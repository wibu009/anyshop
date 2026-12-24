using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Design;

/// <summary>The pages of the web shop as a part of the configuration.</summary>
internal sealed class PagesSection(IMediaLibrary media) : IConfigurationSection
{
    public const string SectionName = "pages";

    public string Name => SectionName;

    public string Description => "Pages of the web shop, made of blocks. The key is the address of the page; \"home\" is the start page. "
        + "Text is plain text and never HTML. Removing a page makes its address answer that it does not exist.";

    public JsonObject ItemSchema => PageSchema;

    internal static JsonObject PageSchema
    {
        get
        {
            var schema = FieldSet.SchemaOf(PageDefinition.Fields);
            schema["properties"]![PageDefinition.BlocksField] = new JsonObject
            {
                ["type"] = "array", ["maxItems"] = PageDefinition.MaxBlocks,
                ["items"] = new JsonObject
                {
                    ["oneOf"] = new JsonArray([.. BlockDefinition.All.Select(block =>
                    {
                        var item = FieldSet.SchemaOf(block.Fields);
                        item["description"] = $"{block.Name}. {block.Description}";
                        item["properties"]!.AsObject().Insert(0, PageDefinition.TypeField, new JsonObject { ["const"] = block.Type });
                        item["required"] = new JsonArray(PageDefinition.TypeField);
                        return (JsonNode)item;
                    })]),
                },
            };
            schema["required"] = new JsonArray("title", PageDefinition.BlocksField);
            return schema;
        }
    }

    /// <summary>All of a page, but only the chosen kinds of blocks in full. The others are names with their fields.</summary>
    internal static JsonObject SchemaFor(IReadOnlyList<string> blocks)
    {
        var schema = PageSchema;
        var items = schema["properties"]![PageDefinition.BlocksField]!["items"]!.AsObject();
        items["oneOf"] = new JsonArray([.. items["oneOf"]!.AsArray().Select(block => blocks.Contains(TypeOf(block!)) ? block!.DeepClone() : new JsonObject
        {
            ["type"] = TypeOf(block!), ["description"] = block!["description"]!.DeepClone(),
            ["fields"] = string.Join(", ", block["properties"]!.AsObject().Select(f => f.Key).Where(name => name != PageDefinition.TypeField)),
        })]);
        return schema;

        static string TypeOf(JsonNode block) => block["properties"]![PageDefinition.TypeField]!["const"]!.ToString();
    }

    public Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, JsonObject>>(ReadOnlyDictionary<string, JsonObject>.Empty);

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => Task.CompletedTask;

    public async Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = items.SelectMany(page => PageDefinition.Check(page.Key, page.Value).Select(p => new ConfigurationProblem(Name, page.Key, p.Field, p.Message)))
            .ToList();
        if (items.Count > PageDefinition.MaxPages)
        {
            problems.Add(new ConfigurationProblem(Name, "", "", $"A web shop can have at most {PageDefinition.MaxPages} pages."));
        }

        foreach (var (key, page) in items)
        {
            if (!await media.ExistAsync([.. PageDefinition.Images(page)], ct))
            {
                problems.Add(new ConfigurationProblem(Name, key, PageDefinition.BlocksField, $"The page \"{key}\" uses a picture that is not in the media library."));
            }
        }

        return problems;
    }

    public Task<ItemDescription> DescribeAsync(string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        if (IsBroken(before) || IsBroken(after))
        {
            return Task.FromResult(new ItemDescription($"Page \"{key}\"", [], []));
        }

        var (old, current) = (before is null ? null : PageDefinition.Complete(before), after is null ? null : PageDefinition.Complete(after));
        var lines = PageDefinition.Fields.Where(f => old is null || current is null || !JsonNode.DeepEquals(old[f.Key], current[f.Key]))
            .Select(f => new DescriptionLine(f.Name, Show(f, old), Show(f, current))).ToList();
        var (oldBlocks, newBlocks) = (Blocks(old), Blocks(current));
        for (var i = 0; i < Math.Max(oldBlocks.Count, newBlocks.Count); i++)
        {
            var (first, second) = (oldBlocks.ElementAtOrDefault(i), newBlocks.ElementAtOrDefault(i));
            if (!JsonNode.DeepEquals(first, second))
            {
                lines.Add(new DescriptionLine($"Block {i + 1}", DescribeBlock(first), DescribeBlock(second)));
            }
        }

        var warnings = new List<string>();
        foreach (var (index, block) in newBlocks.Index())
        {
            if (block[PageDefinition.TypeField]!.ToString() == "countdown" && block["until"]!.ToString().Length == 0)
            {
                warnings.Add($"The countdown in block {index + 1} has no moment. Visitors only see it during an event.");
            }
        }

        if (after is null)
        {
            warnings.Add($"The address /{key} no longer works. Links to it lead nowhere.");
        }

        return Task.FromResult(new ItemDescription($"Page \"{(current ?? old)!["title"]}\" (/{(key == PageDefinition.HomeKey ? "" : key)})", lines, warnings));

        bool IsBroken(JsonObject? page) => page is not null && PageDefinition.Check(key, page).Any();

        static string? Show(Field field, JsonObject? page) => page is null ? null : DesignText.Show(field, page[field.Key]);

        static List<JsonObject> Blocks(JsonObject? page) => page is null ? [] : [.. page[PageDefinition.BlocksField]!.AsArray().Select(b => b!.AsObject())];
    }

    public Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetiredKey>>([]);

    /// <summary>Nothing to copy: pages are read from the published version.</summary>
    public Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct) => Task.CompletedTask;

    /// <summary>Everything in the block that differs from an empty one, so the person sees all of it before approving.</summary>
    internal static string? DescribeBlock(JsonObject? block)
    {
        if (block is null)
        {
            return null;
        }

        var definition = PageDefinition.FindBlock(block)!;
        var parts = definition.Fields.Where(f => !JsonNode.DeepEquals(block[f.Key], f.Default)).Select(f => $"{f.Name}: {DesignText.Show(f, block[f.Key])}");
        return string.Join("; ", parts.Prepend(definition.Name));
    }
}
