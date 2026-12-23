using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.ProductTypes;

/// <summary>Product types as a part of the configuration.</summary>
internal sealed class ProductTypesSection(IProductTypeRepository types, IProductRepository products) : IConfigurationSection
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private sealed record Item(string? Name, TrackingMode? TrackingMode, List<NewAttribute>? Attributes);

    public string Name => "productTypes";

    public string Description =>
        "Kinds of products, such as books, and the attributes their products have. Removing a type or an attribute archives it: "
        + "existing products keep it, new products cannot use it. Keep the key of an attribute when you rename it.";

    public JsonObject ItemSchema => JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "name": { "type": "string", "maxLength": 100, "description": "Shown to people. Unique among product types." },
            "trackingMode": { "enum": ["Quantity"], "description": "How stock is counted. Quantity is the only mode so far." },
            "attributes": {
              "type": "array",
              "maxItems": 50,
              "items": {
                "type": "object",
                "properties": {
                  "key": { "type": "string", "pattern": "^[a-z0-9-]{1,50}$", "description": "Never changes, so stored values keep their meaning." },
                  "name": { "type": "string", "maxLength": 100 },
                  "kind": { "enum": ["Text", "Number", "YesNo", "Choice"] },
                  "required": { "type": "boolean" },
                  "choices": { "type": "array", "items": { "type": "string" }, "description": "Only for the kind Choice." }
                },
                "required": ["key", "name", "kind"],
                "additionalProperties": false
              }
            }
          },
          "required": ["name", "attributes"],
          "additionalProperties": false,
          "examples": [
            {
              "name": "Book",
              "attributes": [
                { "key": "author", "name": "Author", "kind": "Text", "required": true },
                { "key": "cover", "name": "Cover", "kind": "Choice", "choices": ["Hard", "Soft"] }
              ]
            }
          ]
        }
        """)!.AsObject();

    public async Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        (await types.GetAllAsync(ct)).Where(t => !t.IsArchived).ToDictionary(t => t.Key, t => ToJson(t.ToDefinition()));

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => types.LockAsync(changedKeys, ct);

    public async Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        var existing = (await types.GetAllAsync(ct)).ToDictionary(t => t.Key);
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in items)
        {
            var definition = Read(key, value);
            if (!definition.IsSuccess)
            {
                problems.AddRange(definition.Error.Fields.Select(f => new ConfigurationProblem(Name, key, f.Key, f.Value)));
                continue;
            }

            if (!names.TryAdd(definition.Value.Name, key))
            {
                problems.Add(new ConfigurationProblem(Name, key, "name",
                    $"The product types \"{names[definition.Value.Name]}\" and \"{key}\" have the same name, \"{definition.Value.Name}\"."));
            }

            if (existing.TryGetValue(key, out var type))
            {
                await CheckValuesInUseAsync(type, definition.Value, problems, ct);
            }
        }

        return problems;
    }

    public async Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var existing = (await types.GetAllAsync(ct)).ToDictionary(t => t.Key);
        foreach (var (key, value) in items)
        {
            var definition = Read(key, value).Value;
            if (existing.TryGetValue(key, out var type))
            {
                type.Apply(definition);
            }
            else
            {
                types.Add(ProductType.Create(key, definition));
            }
        }

        foreach (var type in existing.Values.Where(t => !items.ContainsKey(t.Key)))
        {
            type.Archive();
        }
    }

    /// <summary>A change must not turn values that products already have into nonsense.</summary>
    private async Task CheckValuesInUseAsync(
        ProductType type, ProductTypeDefinition definition, List<ConfigurationProblem> problems, CancellationToken ct)
    {
        foreach (var (index, attribute) in definition.Attributes.Index())
        {
            if (type.Attributes.FirstOrDefault(a => a.Key == attribute.Key) is not { } old)
            {
                continue;
            }

            if (old.Kind != attribute.Kind)
            {
                if (await products.AnyWithAttributeAsync(type.Id, attribute.Key, ct))
                {
                    problems.Add(new ConfigurationProblem(Name, type.Key, $"attributes.{index}",
                        $"Products of \"{type.Name}\" already have a value for \"{old.Name}\", so it cannot change from {old.Kind} to {attribute.Kind}. "
                        + "Add a new attribute with another key instead."));
                }
            }
            else if (old.Choices.Except(attribute.Choices).ToList() is { Count: > 0 } removed
                && await products.FindUsedChoiceAsync(type.Id, attribute.Key, removed, ct) is { } used)
            {
                problems.Add(new ConfigurationProblem(Name, type.Key, $"attributes.{index}",
                    $"Products of \"{type.Name}\" use the choice \"{used}\" of \"{old.Name}\", so it cannot be removed."));
            }
        }
    }

    private static Result<ProductTypeDefinition> Read(string key, JsonObject value)
    {
        try
        {
            var item = value.Deserialize<Item>(Json)!;
            return ProductTypeDefinition.Create(item.Name, item.TrackingMode, item.Attributes);
        }
        catch (JsonException e)
        {
            return Error.InvalidField("", $"The product type \"{key}\" does not match the schema at {e.Path ?? "$"}.");
        }
    }

    private static JsonObject ToJson(ProductTypeDefinition definition) => JsonSerializer.SerializeToNode(
        new Item(definition.Name, definition.TrackingMode,
            [.. definition.Attributes.Select(a => new NewAttribute(a.Key, a.Name, a.Kind, a.Required, a.Choices))]), Json)!.AsObject();
}
