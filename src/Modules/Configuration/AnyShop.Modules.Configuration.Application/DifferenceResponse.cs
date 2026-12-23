using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Configuration.Application;

/// <param name="Before">The exact value, for people who want to check the description against it.</param>
/// <param name="After">The exact value.</param>
public sealed record DifferenceResponse(
    string Section, string Key, string Kind, string Title, IReadOnlyList<DescriptionLine> Lines, IReadOnlyList<string> Warnings,
    JsonObject? Before, JsonObject? After);
