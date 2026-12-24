using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Application;

/// <summary>Copies the JSON an author sent, and refuses what could not be stored or would be ambiguous.</summary>
internal static class DraftValue
{
    /// <summary>Far more than any item needs, and far less than the JSON readers that show it later accept.</summary>
    private const int MaxDepth = 10;

    /// <summary>Whether an item that was put together from parts could also have been sent as a whole.</summary>
    public static bool IsGood(JsonNode? node, int depth = 1) => depth <= MaxDepth && node switch
    {
        JsonObject o => HasClearNames(o.Select(p => p.Key)) && o.All(p => IsGood(p.Value, depth + 1)),
        JsonArray list => list.All(item => IsGood(item, depth + 1)),
        _ => true,
    };

    public const string Requirement = "The value cannot repeat a field, nest deeply or hold huge numbers.";

    /// <summary>A part of an item. The whole item is read again before it is saved.</summary>
    public static bool TryCopy(JsonElement element, out JsonNode? value)
    {
        try
        {
            value = Copy(element, 1);
            return true;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            value = null;
            return false;
        }
    }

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
                if (!HasClearNames(element.EnumerateObject().Select(p => p.Name)))
                {
                    throw new ArgumentException("A field appears twice.");
                }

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

    /// <summary>Drafts are read back without looking at capital letters, so "title" and "Title" are the same field.</summary>
    private static bool HasClearNames(IEnumerable<string> names) => names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).All(g => g.Count() == 1);

    private static string Text(string text) =>
        text.Contains('\0') ? throw new ArgumentException("Text cannot contain a NUL character.") : text;
}
