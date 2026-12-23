using System.Text.Json.Nodes;

namespace AnyShop.Modules.Storefront.Domain.Design;

/// <summary>Checks and completes objects that consist of <see cref="Field"/>s.</summary>
public static class FieldSet
{
    /// <summary>A missing field is fine and has its default. An unknown or wrong one is a problem, never a guess.</summary>
    /// <param name="path">Where the object is, for example <c>blocks.2.</c>.</param>
    public static IEnumerable<(string Field, string Message)> Check(IReadOnlyList<Field> fields, JsonObject value, string path = "")
    {
        foreach (var (key, node) in value)
        {
            if (fields.FirstOrDefault(f => f.Key == key) is not { } field)
            {
                yield return ($"{path}{key}", $"There is no field \"{key}\" here.");
            }
            else if (!field.Accepts(node))
            {
                yield return ($"{path}{key}", $"\"{field.Name}\" must be {field.Requirement}.");
            }
            else if (field is ListField list)
            {
                foreach (var problem in node!.AsArray().SelectMany((item, i) => Check(list.Fields, item!.AsObject(), $"{path}{key}.{i}.")))
                {
                    yield return problem;
                }
            }
        }
    }

    /// <summary>The value with every default filled in. Only for a value that passed the check.</summary>
    public static JsonObject Complete(IReadOnlyList<Field> fields, JsonObject value) =>
        new(fields.Select(field => KeyValuePair.Create(field.Key, value[field.Key] is not { } node
            ? field.Default.DeepClone()
            : field is ListField list
                ? new JsonArray([.. node.AsArray().Select(item => (JsonNode)Complete(list.Fields, item!.AsObject()))])
                : (JsonNode?)node.DeepClone())));

    /// <summary>The pictures that the value uses.</summary>
    public static IEnumerable<Guid> Images(IReadOnlyList<Field> fields, JsonObject value) => fields.SelectMany(field => (field, value[field.Key]) switch
    {
        (ImageField, JsonValue node) when Guid.TryParse(node.ToString(), out var id) => [id],
        (ListField list, JsonArray items) => items.OfType<JsonObject>().SelectMany(item => Images(list.Fields, item)),
        _ => Enumerable.Empty<Guid>(),
    });

    public static JsonObject SchemaOf(IReadOnlyList<Field> fields) => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject(fields.Select(f =>
        {
            var schema = f.Schema;
            schema["description"] = $"{f.Name}. {f.Description} {schema["description"]}".Trim();
            if (f is not ListField)
            {
                schema["default"] = f.Default;
            }

            return KeyValuePair.Create(f.Key, (JsonNode?)schema);
        })),
        ["additionalProperties"] = false,
    };
}
