using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Application;

/// <summary>Copies the JSON an author sent, and refuses what could not be stored or would be ambiguous.</summary>
internal static class DraftValue
{
    /// <summary>Far more than any item needs, and far less than the JSON readers that show it later accept.</summary>
    private const int MaxDepth = 10;

    public static bool TryRead(JsonElement element, out JsonObject? value)
    {
        value = null;
        try
        {
            value = Copy(element, 1) as JsonObject;
            return value is not null;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            // Half of a Unicode pair, a NUL character, a huge number, deep nesting, or the same field twice.
            return false;
        }
    }

    private static JsonNode? Copy(JsonElement element, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new ArgumentException("The value is nested too deeply.");
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var copy = new JsonObject();
                foreach (var property in element.EnumerateObject())
                {
                    copy.Add(Text(property.Name), Copy(property.Value, depth + 1));
                }

                return copy;
            case JsonValueKind.Array:
                return new JsonArray([.. element.EnumerateArray().Select(item => Copy(item, depth + 1))]);
            case JsonValueKind.String:
                return JsonValue.Create(Text(element.GetString()!));
            case JsonValueKind.Number:
                return element.TryGetDecimal(out var number)
                    ? JsonValue.Create(number)
                    : throw new ArgumentException("The number is too large.");
            default:
                return JsonNode.Parse(element.GetRawText());
        }
    }

    private static string Text(string text) =>
        text.Contains('\0') ? throw new ArgumentException("Text cannot contain a NUL character.") : text;
}
