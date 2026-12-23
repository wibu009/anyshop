using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Application;

/// <summary>Copies the JSON an author sent, and refuses what could not be stored or would be ambiguous.</summary>
internal static class DraftValue
{
    public static bool TryRead(JsonElement element, out JsonObject? value)
    {
        value = null;
        try
        {
            value = Copy(element) as JsonObject;
            return value is not null;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            // Half of a Unicode pair, a NUL character, or the same field twice.
            return false;
        }
    }

    private static JsonNode? Copy(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var copy = new JsonObject();
                foreach (var property in element.EnumerateObject())
                {
                    copy.Add(Text(property.Name), Copy(property.Value));
                }

                return copy;
            case JsonValueKind.Array:
                return new JsonArray([.. element.EnumerateArray().Select(Copy)]);
            case JsonValueKind.String:
                return JsonValue.Create(Text(element.GetString()!));
            default:
                return JsonNode.Parse(element.GetRawText());
        }
    }

    private static string Text(string text) =>
        text.Contains('\0') ? throw new ArgumentException("Text cannot contain a NUL character.") : text;
}
