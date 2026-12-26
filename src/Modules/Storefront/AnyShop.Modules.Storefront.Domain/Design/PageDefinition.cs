using System.Text.Json.Nodes;

namespace AnyShop.Modules.Storefront.Domain.Design;

/// <summary>A page of the web shop. Its key is a part of its address; <c>home</c> is the start page.</summary>
public static class PageDefinition
{
    public const string HomeKey = "home";
    public const string BlocksField = "blocks";
    public const string TypeField = "type";
    public const int MaxPages = 50;
    public const int MaxBlocks = 40;

    /// <summary>Addresses that the web shop uses itself.</summary>
    public static readonly IReadOnlyList<string> ReservedKeys = ["products", "product", "cart", "checkout", "track", "order", "paid", "table", "repair", "account", "wishes", "search", "admin", "api"];

    public static readonly IReadOnlyList<Field> Fields =
    [
        new TextField("title", "Title", "Page", "In the menu and in the browser tab.", 80),
        new TextField("description", "Description", "Page", "What search engines show below the title, and apps next to a link that somebody shares.", 200),
        new ImageField("picture", "Picture for shared links", "Page", "Without one, it is the first picture on the page, or the logo."),
        new YesNoField("inMenu", "Show in the menu", "Page", "", true),
        new YesNoField("inFooter", "Show in the footer", "Page", "", false),
        new NumberField("position", "Position in the menu", "Page", "Small numbers come first.", 10, 0, 100),
    ];

    public static IEnumerable<(string Field, string Message)> Check(string key, JsonObject page)
    {
        if (ReservedKeys.Contains(key))
        {
            yield return ("", $"The web shop uses the address \"{key}\" itself. Choose another key.");
        }

        var own = page.DeepClone().AsObject();
        own.Remove(BlocksField);
        foreach (var problem in FieldSet.Check(Fields, own))
        {
            yield return problem;
        }

        if (string.IsNullOrWhiteSpace(own["title"]?.ToString()))
        {
            yield return ("title", $"The page \"{key}\" needs a title.");
        }

        if (page[BlocksField] is not JsonArray blocks || blocks.Count > MaxBlocks)
        {
            yield return (BlocksField, $"A page needs a list of at most {MaxBlocks} blocks.");
            yield break;
        }

        foreach (var (index, node) in blocks.Index())
        {
            if (node is not JsonObject block || FindBlock(block) is not { } definition)
            {
                yield return ($"{BlocksField}.{index}.{TypeField}", $"Block {index + 1} must have one of these types: {string.Join(", ", BlockDefinition.All.Select(b => b.Type))}.");
                continue;
            }

            foreach (var (field, message) in FieldSet.Check(definition.Fields, WithoutType(block), $"{BlocksField}.{index}."))
            {
                yield return (field, $"Block {index + 1}, {definition.Name}: {message}");
            }
        }
    }

    /// <summary>The page with every default filled in. Only for a page that passed the check.</summary>
    public static JsonObject Complete(JsonObject page)
    {
        var own = page.DeepClone().AsObject();
        own.Remove(BlocksField);
        var complete = FieldSet.Complete(Fields, own);
        complete[BlocksField] = new JsonArray([.. page[BlocksField]!.AsArray().Select(node =>
        {
            var block = node!.AsObject();
            var result = FieldSet.Complete(FindBlock(block)!.Fields, WithoutType(block));
            result.Insert(0, TypeField, block[TypeField]!.DeepClone());
            return (JsonNode)result;
        })]);
        return complete;
    }

    /// <summary>The picture for shared links comes first.</summary>
    public static IEnumerable<Guid> Images(JsonObject page) =>
        FieldSet.Images(Fields, page).Concat((page[BlocksField] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany(block => FindBlock(block) is { } definition ? FieldSet.Images(definition.Fields, block) : []));

    public static BlockDefinition? FindBlock(JsonObject block) =>
        block[TypeField] is JsonValue value && value.TryGetValue(out string? type) ? BlockDefinition.All.FirstOrDefault(b => b.Type == type) : null;

    private static JsonObject WithoutType(JsonObject block)
    {
        var rest = block.DeepClone().AsObject();
        rest.Remove(TypeField);
        return rest;
    }
}
