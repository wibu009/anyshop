using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Domain;

public enum DifferenceKind
{
    Added,
    Changed,
    Removed,
}

public sealed record ItemDifference(string Section, string Key, DifferenceKind Kind, JsonObject? Before, JsonObject? After);
