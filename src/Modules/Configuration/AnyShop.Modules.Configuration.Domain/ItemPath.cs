using System.Globalization;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Domain;

/// <summary>
/// Changes one part of an item, so nobody has to send a whole page to change a title. In a list, <c>2</c> is the third
/// entry, <c>+2</c> puts a new one before it, and <c>-</c> adds one at the end.
/// </summary>
public static class ItemPath
{
    private const int MaxParts = 10;

    /// <returns>What is wrong with the path, or null if the item has changed.</returns>
    public static string? Apply(JsonObject item, string path, JsonNode? value)
    {
        var parts = path.Split('/');
        if (parts.Length > MaxParts || parts.Any(p => p.Length == 0))
        {
            return "Write a path such as blocks/2/title.";
        }

        JsonNode at = item;
        foreach (var part in parts[..^1])
        {
            var next = at switch
            {
                JsonObject o => o[part],
                JsonArray list when Index(part) is { } i && i < list.Count => list[i],
                _ => null,
            };
            if (next is not (JsonObject or JsonArray))
            {
                return $"There is no \"{part}\" to go into.";
            }

            at = next;
        }

        var last = parts[^1];
        switch (at)
        {
            case JsonObject o when value is null:
                o.Remove(last);
                return null;
            case JsonObject o:
                o[last] = value;
                return null;
            case JsonArray list when last == "-" && value is not null:
                list.Add(value);
                return null;
            case JsonArray list when last.StartsWith('+') && value is not null && Index(last[1..]) is { } before && before <= list.Count:
                list.Insert(before, value);
                return null;
            case JsonArray list when Index(last) is { } i && i < list.Count:
                if (value is null)
                {
                    list.RemoveAt(i);
                }
                else
                {
                    list[i] = value;
                }

                return null;
            default:
                return $"The list has no entry \"{last}\". Use a number from 0, +number to put something before it, or - for the end.";
        }
    }

    private static int? Index(string part) => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ? index : null;
}
