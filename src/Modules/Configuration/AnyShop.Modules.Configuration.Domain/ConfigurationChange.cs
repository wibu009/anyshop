using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Domain;

/// <param name="Value">The new item, or null to remove it.</param>
public sealed record ConfigurationChange(string Section, string Key, JsonObject? Value);
