using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Domain.Products;

/// <summary>Checks attribute values against the product type and converts them to clean JSON.</summary>
internal static class AttributeValues
{
    private const int MaxTextLength = 500;

    public static JsonObject Validate(
        IReadOnlyList<AttributeDefinition> definitions, IReadOnlyDictionary<string, JsonElement>? values, InputChecks checks)
    {
        values ??= ReadOnlyDictionary<string, JsonElement>.Empty;
        var result = new JsonObject();

        foreach (var unknown in values.Keys.Where(key => definitions.All(d => d.Key != key)))
        {
            checks.Fail($"attributes.{unknown}", "This product type has no such attribute.");
        }

        foreach (var definition in definitions)
        {
            var field = $"attributes.{definition.Key}";
            if (!values.TryGetValue(definition.Key, out var value) || IsEmpty(value))
            {
                checks.That(!definition.Required, field, $"{definition.Name} is required.");
                continue;
            }

            if (Convert(definition, value) is { } converted)
            {
                result[definition.Key] = converted;
            }
            else
            {
                checks.Fail(field, definition.Kind switch
                {
                    AttributeKind.Number => $"{definition.Name} must be a number.",
                    AttributeKind.YesNo => $"{definition.Name} must be yes or no.",
                    AttributeKind.Choice => $"{definition.Name} must be one of: {string.Join(", ", definition.Choices)}.",
                    _ => $"{definition.Name} must be text of at most {MaxTextLength} characters.",
                });
            }
        }

        return result;
    }

    private static bool IsEmpty(JsonElement value) =>
        value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
        || (value.ValueKind == JsonValueKind.String && TryGetText(value, out var text) && string.IsNullOrWhiteSpace(text));

    /// <summary>False for text that cannot be stored: half of a Unicode pair, or a NUL character.</summary>
    private static bool TryGetText(JsonElement value, out string text)
    {
        try
        {
            text = value.GetString()!.Trim();
            return !text.Contains('\0');
        }
        catch (InvalidOperationException)
        {
            text = "";
            return false;
        }
    }

    private static JsonValue? Convert(AttributeDefinition definition, JsonElement value)
    {
        string? text = null;
        if (value.ValueKind == JsonValueKind.String && !TryGetText(value, out text))
        {
            return null;
        }

        return definition.Kind switch
        {
            AttributeKind.Text when text is { Length: <= MaxTextLength } => JsonValue.Create(text),
            AttributeKind.Choice when text is not null && definition.Choices.Contains(text) => JsonValue.Create(text),
            AttributeKind.YesNo when value.ValueKind is JsonValueKind.True or JsonValueKind.False =>
                JsonValue.Create(value.GetBoolean()),
            AttributeKind.Number when decimal.TryParse(
                text ?? (value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) =>
                JsonValue.Create(number),
            _ => null,
        };
    }
}
