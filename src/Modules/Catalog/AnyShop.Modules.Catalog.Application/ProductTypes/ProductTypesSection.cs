using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AnyShop.Common.Application.Serialization;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.Recipes;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Catalog.Application.ProductTypes;

/// <summary>Product types as a part of the configuration.</summary>
internal sealed class ProductTypesSection(IProductTypeRepository types, IProductRepository products, IStockHistory stockHistory, ISaleHistory saleHistory, IRecipeRepository recipes, Currency currency)
    : IConfigurationSection
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        // Strict on purpose: a field that is almost right must be a problem, not a different meaning.
        PropertyNameCaseInsensitive = false,
        Converters = { new ExactEnumConverter<AttributeKind>(), new ExactEnumConverter<TrackingMode>(), new ExactEnumConverter<UnitOfMeasure>() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed record Item(
        string? Name, TrackingMode? TrackingMode, decimal? TaxRate, List<NewAttribute>? Attributes, List<NewOption>? Options,
        List<NewExtraGroup>? Extras = null, bool? IsIngredient = null, UnitOfMeasure? Unit = null, int? WarrantyMonths = null);

    public string Name => "productTypes";

    public string Description =>
        "Kinds of products, such as books, and the attributes their products have. Options such as size make variants. Removing a type, an attribute or an option archives it: "
        + "existing products keep it, new products cannot use it. Keep the key of an attribute or option when you rename it.";

    public JsonObject ItemSchema => JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "name": { "type": "string", "maxLength": 100, "description": "Shown to people. Unique among product types." },
            "trackingMode": { "enum": ["Quantity", "Batch", "Serial", "None", "Bundle"], "description": "Quantity counts pieces, or whatever unit says. Batch does the same and also keeps the batch and the expiry date of everything that arrives, such as for food and medicine: what expires first is sold first, and nothing expired is sold. Serial gives every piece its own serial number, such as a phone. None is for what is made when somebody orders it, such as a coffee, and for services: it has no stock and is never sold out. Bundle is several goods for one price, such as a gift box: a sale takes its parts out of the stock, and it has no extras. Cannot change once there was stock or a sale." },
            "warrantyMonths": { "type": "integer", "minimum": 0, "maximum": 240, "description": "How many months the shop repairs a piece for free. Every sale copies it." },
            "unit": { "enum": ["Piece", "Kilogram", "Meter", "Liter"], "description": "What the prices, costs and quantities are about. Everything but Piece is sold with up to three decimals, such as 0.35 kilograms, and needs the trackingMode Quantity or Batch and no extras. Piece if missing. Cannot change once there was stock or a sale." },
            "taxRate": { "type": "number", "minimum": 0, "maximum": 100, "description": "The tax percentage. The setting prices-include-tax says whether prices contain it. 0 if missing." },
            "isIngredient": { "type": "boolean", "description": "Only used to make other things, such as milk for coffee. Nobody sells it. Its stock is counted in grams, milliliters or pieces, so trackingMode is Quantity or Batch. The recipes are not a part of the configuration." },
            "options": {
              "type": "array",
              "maxItems": 3,
              "description": "What makes variants of one product. Every combination of values gets its own SKU, price and stock.",
              "items": {
                "type": "object",
                "properties": {
                  "key": { "type": "string", "pattern": "^[a-z0-9-]{1,50}$" },
                  "name": { "type": "string", "maxLength": 100 },
                  "values": { "type": "array", "items": { "type": "string" }, "description": "Suggestions. A product may use other values." }
                },
                "required": ["key", "name"],
                "additionalProperties": false
              }
            },
            "extras": {
              "type": "array",
              "maxItems": 10,
              "description": "What a customer chooses for one piece while buying, such as a topping with its price, or less ice. It makes no variants. For what needs its own stock or SKU, use options.",
              "items": {
                "type": "object",
                "properties": {
                  "key": { "type": "string", "pattern": "^[a-z0-9-]{1,50}$" },
                  "name": { "type": "string", "maxLength": 100 },
                  "required": { "type": "boolean", "description": "The customer has to choose something." },
                  "most": { "type": "integer", "minimum": 1, "maximum": 50, "description": "How many things of this group one piece can have. 1 if missing." },
                  "items": {
                    "type": "array",
                    "minItems": 1,
                    "maxItems": 50,
                    "items": {
                      "type": "object",
                      "properties": {
                        "key": { "type": "string", "pattern": "^[a-z0-9-]{1,50}$" },
                        "name": { "type": "string", "maxLength": 100 },
                        "price": { "type": "number", "minimum": 0, "description": "Added to the price of one piece. 0 if missing." }
                      },
                      "required": ["key", "name"],
                      "additionalProperties": false
                    }
                  }
                },
                "required": ["key", "name", "items"],
                "additionalProperties": false
              }
            },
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
            },
            {
              "name": "T-shirt",
              "taxRate": 8,
              "attributes": [{ "key": "material", "name": "Material", "kind": "Text" }],
              "options": [{ "key": "size", "name": "Size", "values": ["S", "M", "L"] }, { "key": "color", "name": "Color" }]
            }
          ]
        }
        """)!.AsObject();

    public async Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        (await types.GetAllAsync(ct)).Where(t => !t.IsArchived).ToDictionary(t => t.Key, t => ToJson(t.ToDefinition()));

    public async Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct)
    {
        await types.LockAsync(changedKeys, ct);
        // Sales and receipts lock variants, so none of them can start or finish while the type changes.
        await products.LockVariantsAsync(await products.GetVariantIdsAsync(changedKeys, ct), ct);
    }

    public async Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        var existing = (await types.GetAllAsync(ct)).ToDictionary(t => t.Key);
        
        // Exact names, as before there were versions: a shop may have both "Book" and "book".
        var names = new Dictionary<string, string>();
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
                    $"Two product types are named \"{definition.Value.Name}\": \"{names[definition.Value.Name]}\" and \"{key}\"."));
            }

            if (existing.TryGetValue(key, out var type))
            {
                await CheckValuesInUseAsync(type, definition.Value, problems, ct);
            }
        }

        return problems;
    }

    public async Task<ItemDescription> DescribeAsync(
        string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        var (old, current) = (ReadOrNull(key, before), ReadOrNull(key, after));
        if ((before is not null && old is null) || (after is not null && current is null))
        {
            return new ItemDescription($"Product type \"{key}\"", [], []);
        }

        var type = isPending ? (await types.GetAllAsync(ct)).SingleOrDefault(t => t.Key == key) : null;
        var count = type is null ? 0 : await products.CountByTypeAsync(type.Id, ct);
        var warnings = new List<string>();
        if (type is { IsArchived: true } && current is not null)
        {
            warnings.Add($"This key belongs to the archived product type \"{type.Name}\", so publishing brings that type back. "
                + $"Its {count} existing products become products of \"{current.Name}\".");
            old = type.ToDefinition();
        }

        if (current is null)
        {
            warnings.Add($"The type is archived. Its {(isPending ? $"{count} " : "")}existing products can still be sold, but no new ones can be added.");
        }

        var lines = new List<DescriptionLine>
        {
            new("Name", old?.Name, current?.Name),
            new("Stock is counted by", DescribeMode(old?.TrackingMode), DescribeMode(current?.TrackingMode)),
            new("Sold by", DescribeUnit(old), DescribeUnit(current)),
            new("Tax rate", DescribeTax(old), DescribeTax(current)),
        };
        if (old?.WarrantyMonths > 0 || current?.WarrantyMonths > 0)
        {
            lines.Insert(3, new DescriptionLine("Months of warranty", old is null ? null : $"{old.WarrantyMonths}", current is null ? null : $"{current.WarrantyMonths}"));
        }

        if (old?.IsIngredient == true || current?.IsIngredient == true)
        {
            lines.Insert(3, new DescriptionLine("Only an ingredient", old is null ? null : old.IsIngredient ? "Yes" : "No", current is null ? null : current.IsIngredient ? "Yes" : "No"));
        }

        var keys = (old?.Attributes ?? []).Concat(current?.Attributes ?? []).Select(a => a.Key).Distinct();
        foreach (var attributeKey in keys)
        {
            var (oldAttribute, newAttribute) = (Find(old, attributeKey), Find(current, attributeKey));
            lines.Add(new DescriptionLine($"Attribute {attributeKey}", Describe(oldAttribute),
                newAttribute is null && current is not null ? "Archived: existing products keep their value, new ones do not have it" : Describe(newAttribute)));
            if (oldAttribute is null && type?.Attributes.FirstOrDefault(a => a.IsArchived && a.Key == attributeKey) is { } archived)
            {
                warnings.Add($"The key \"{attributeKey}\" belongs to the archived attribute \"{archived.Name}\", so publishing brings it back with the values that products already have.");
            }
        }

        foreach (var optionKey in (old?.Options ?? []).Concat(current?.Options ?? []).Select(o => o.Key).Distinct())
        {
            var (oldOption, newOption) = (old?.Options.FirstOrDefault(o => o.Key == optionKey), current?.Options.FirstOrDefault(o => o.Key == optionKey));
            lines.Add(new DescriptionLine($"Option {optionKey}", DescribeOption(oldOption),
                newOption is null && current is not null ? "Archived: existing variants keep their value, new ones do not have it" : DescribeOption(newOption)));
            if (oldOption is null && type?.Options.FirstOrDefault(o => o.IsArchived && o.Key == optionKey) is { } archived)
            {
                warnings.Add($"The key \"{optionKey}\" belongs to the archived option \"{archived.Name}\", so publishing brings it back with the values that variants already have.");
            }
        }

        if (type is not null && current is not null)
        {
            var isNew = current.Extras.SelectMany(g => g.Items, (g, i) => (Id: $"{g.Key}/{i.Key}", i.Name)).Where(e => old?.Extras.Any(g => g.Items.Any(i => $"{g.Key}/{i.Key}" == e.Id)) != true).ToList();
            var known = isNew.Count == 0 ? [] : await recipes.GetExtraIdsAsync(type.Id, ct);
            warnings.AddRange(isNew.Where(e => known.Contains(e.Id)).Select(e => $"The key \"{e.Id}\" had a recipe before, so \"{e.Name}\" takes the same ingredients again. Look at the recipe after publishing."));
        }

        foreach (var groupKey in (old?.Extras ?? []).Concat(current?.Extras ?? []).Select(g => g.Key).Distinct())
        {
            lines.Add(new DescriptionLine($"Extra {groupKey}", DescribeExtras(old?.Extras.FirstOrDefault(g => g.Key == groupKey)),
                DescribeExtras(current?.Extras.FirstOrDefault(g => g.Key == groupKey))));
        }

        AddOrder("Order of attributes", old?.Attributes.Select(a => (a.Key, a.Name)), current?.Attributes.Select(a => (a.Key, a.Name)));
        AddOrder("Order of options", old?.Options.Select(o => (o.Key, o.Name)), current?.Options.Select(o => (o.Key, o.Name)));

        AddOrder("Order of extras", old?.Extras.Select(g => (g.Key, g.Name)), current?.Extras.Select(g => (g.Key, g.Name)));

        return new ItemDescription($"Product type \"{(current ?? old)!.Name}\"", lines, warnings);

        // Only if the ones that stay change places. The order decides how forms, labels and new SKUs look.
        void AddOrder(string label, IEnumerable<(string Key, string Name)>? before, IEnumerable<(string Key, string Name)>? after)
        {
            var (first, second) = (before?.ToList() ?? [], after?.ToList() ?? []);
            if (!first.Select(x => x.Key).Intersect(second.Select(x => x.Key)).SequenceEqual(second.Select(x => x.Key).Intersect(first.Select(x => x.Key))))
            {
                lines.Add(new DescriptionLine(label, string.Join(", ", first.Select(x => x.Name)), string.Join(", ", second.Select(x => x.Name))));
            }
        }

        static string? DescribeTax(ProductTypeDefinition? definition) => definition is null ? null : $"{DecimalText.Format(definition.TaxRate)}%";

        static string? DescribeOption(OptionDefinition? o) =>
            o is null ? null : o.Values.Count > 0 ? $"{o.Name}, suggested: {string.Join(" / ", o.Values)}" : o.Name;

        static string? DescribeExtras(ExtraGroup? g) => g is null ? null
            : $"{g.Name}, {(g.Required ? "required" : "optional")}, at most {g.Most}: {string.Join(" / ", g.Items.Select(i => i.Price == 0 ? i.Name : $"{i.Name} +{DecimalText.Format(i.Price)}"))}";

        static AttributeDefinition? Find(ProductTypeDefinition? definition, string attributeKey) =>
            definition?.Attributes.FirstOrDefault(a => a.Key == attributeKey);

        static string? Describe(AttributeDefinition? a) => a is null
            ? null
            : $"{a.Name}: {a.Kind}, {(a.Required ? "required" : "optional")}{(a.Choices.Count > 0 ? $", choices: {string.Join(" / ", a.Choices)}" : "")}";
    }

    public async Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) =>
    [
        .. (await types.GetAllAsync(ct)).OrderBy(t => t.Key, StringComparer.Ordinal).SelectMany(t => t.IsArchived
            ? [new RetiredKey(t.Key, t.Name)]
            : t.Attributes.Where(a => a.IsArchived).Select(a => new RetiredKey($"{t.Key}/{a.Key}", a.Name))
                .Concat(t.Options.Where(o => o.IsArchived).Select(o => new RetiredKey($"{t.Key}/{o.Key}", o.Name)))),
    ];

    public async Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var existing = (await types.GetAllAsync(ct)).ToDictionary(t => t.Key);
        foreach (var (key, value) in items)
        {
            var definition = Read(key, value).Value;
            if (existing.TryGetValue(key, out var type))
            {
                // Only what changes is locked, so nothing else may be written, not even with the same content.
                if (type.IsArchived || !JsonNode.DeepEquals(ToJson(type.ToDefinition()), ToJson(definition)))
                {
                    type.Apply(definition);
                }
            }
            else
            {
                types.Add(ProductType.Create(key, definition));
            }
        }

        foreach (var type in existing.Values.Where(t => !t.IsArchived && !items.ContainsKey(t.Key)))
        {
            type.Archive();
        }
    }

    private static string? DescribeUnit(ProductTypeDefinition? definition) => definition?.Unit switch
    {
        null => null,
        UnitOfMeasure.Kilogram => "The kilogram",
        UnitOfMeasure.Meter => "The meter",
        UnitOfMeasure.Liter => "The liter",
        _ => "The piece",
    };

    /// <summary>For people. The names in the code are too short to be understood.</summary>
    private static string? DescribeMode(TrackingMode? mode) => mode switch
    {
        null => null,
        TrackingMode.Serial => "Serial number",
        TrackingMode.Batch => "Batches with expiry dates",
        TrackingMode.None => "Made to order",
        TrackingMode.Bundle => "Its parts",
        _ => "Pieces",
    };

    /// <summary>A change must not turn values that products already have into nonsense.</summary>
    private async Task CheckValuesInUseAsync(
        ProductType type, ProductTypeDefinition definition, List<ConfigurationProblem> problems, CancellationToken ct)
    {
        if (definition.TrackingMode != type.TrackingMode && await products.GetVariantIdsAsync([type.Key], ct) is var variants)
        {
            if (await stockHistory.AnyAsync(variants, ct))
            {
                problems.Add(new ConfigurationProblem(Name, type.Key, "trackingMode",
                    $"Products of \"{type.Name}\" already had stock, so the way it is counted cannot change from {DescribeMode(type.TrackingMode)} to {DescribeMode(definition.TrackingMode)}."));
            }
            else if (await saleHistory.AnyAsync(variants, ct))
            {
                // They left no trace in the stock: they have none, or customers ordered them before they came. A return or an open order would then move goods in the wrong way.
                problems.Add(new ConfigurationProblem(Name, type.Key, "trackingMode",
                    $"Products of \"{type.Name}\" were sold already, so the way they are counted cannot change. Make a new product type."));
            }
            else if (definition.TrackingMode is not (TrackingMode.Quantity or TrackingMode.Batch) && await products.AnyPreorderAsync(type.Id, ct))
            {
                problems.Add(new ConfigurationProblem(Name, type.Key, "trackingMode",
                    $"Customers can order products of \"{type.Name}\" before they are there, and that needs a quantity. Turn it off for these products first."));
            }
            else if (await recipes.AnyForTypeAsync(type.Id, ct))
            {
                problems.Add(new ConfigurationProblem(Name, type.Key, "trackingMode",
                    $"Products of \"{type.Name}\" have a recipe or are in one. Empty these recipes before you change the way they are counted."));
            }
            else if (await saleHistory.IsOnTabAsync(variants, ct))
            {
                problems.Add(new ConfigurationProblem(Name, type.Key, "trackingMode",
                    $"A table ordered products of \"{type.Name}\" and has not paid yet. Change the way they are counted after that."));
            }
        }

        if (definition.Unit != type.Unit && await products.GetVariantIdsAsync([type.Key], ct) is var counted)
        {
            // Ten pieces would become ten kilograms.
            if (await stockHistory.AnyAsync(counted, ct) || await saleHistory.AnyAsync(counted, ct) || await saleHistory.IsOnTabAsync(counted, ct) || await recipes.AnyForTypeAsync(type.Id, ct))
            {
                problems.Add(new ConfigurationProblem(Name, type.Key, "unit",
                    $"Products of \"{type.Name}\" already had stock, were sold or are in a recipe, so what they are sold by cannot change. Make a new product type."));
            }
        }

        if (definition.IsIngredient && !type.IsIngredient && await products.AnyOnlineAsync(type.Id, ct))
        {
            problems.Add(new ConfigurationProblem(Name, type.Key, "isIngredient",
                $"The web shop shows products of \"{type.Name}\", so they cannot become ingredients. Take them out of the web shop first."));
        }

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

    private ProductTypeDefinition? ReadOrNull(string key, JsonObject? value) =>
        value is not null && Read(key, value) is { IsSuccess: true } definition ? definition.Value : null;

    private Result<ProductTypeDefinition> Read(string key, JsonObject value)
    {
        try
        {
            var item = value.Deserialize<Item>(Json)!;
            return ProductTypeDefinition.Create(item.Name, item.TrackingMode, item.TaxRate, item.Attributes, item.Options, item.Extras, item.IsIngredient ?? false, item.Unit, currency, item.WarrantyMonths);
        }
        catch (JsonException e)
        {
            return Error.InvalidField("", $"The product type \"{key}\" does not match the schema at {e.Path ?? "$"}.");
        }
    }

    private static JsonObject ToJson(ProductTypeDefinition definition) => JsonSerializer.SerializeToNode(
        new Item(definition.Name, definition.TrackingMode, definition.TaxRate,
            [.. definition.Attributes.Select(a => new NewAttribute(a.Key, a.Name, a.Kind, a.Required, a.Choices))],
            [.. definition.Options.Select(o => new NewOption(o.Key, o.Name, o.Values))],
            // Nothing if there are none, so a type from before there were extras has not changed.
            definition.Extras.Count == 0 ? null : [.. definition.Extras.Select(g => new NewExtraGroup(g.Key, g.Name, g.Required, g.Most, [.. g.Items.Select(i => new NewExtra(i.Key, i.Name, i.Price))]))],
            definition.IsIngredient ? true : null, definition.Unit == UnitOfMeasure.Piece ? null : definition.Unit, definition.WarrantyMonths == 0 ? null : definition.WarrantyMonths), Json)!.AsObject();
}
