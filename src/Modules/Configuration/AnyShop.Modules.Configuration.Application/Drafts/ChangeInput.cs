using System.Text.Json;

namespace AnyShop.Modules.Configuration.Application.Drafts;

/// <summary>One change as the author sent it.</summary>
/// <param name="Value">The complete new item, or null to remove the item.</param>
public sealed record ChangeInput(string? Section, string? Key, JsonElement? Value);
