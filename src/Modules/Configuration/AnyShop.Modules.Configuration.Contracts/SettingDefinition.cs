using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>
/// One thing a shop can decide for itself, such as how long goods can be returned. The module that uses a setting
/// registers it, and then it can be changed through a draft like any other configuration.
/// </summary>
/// <param name="Group">Settings of one group are shown together.</param>
public abstract record SettingDefinition(string Key, string Group, string Name, string Description)
{
    /// <summary>What a value must be, for the people and AI assistants that write drafts.</summary>
    public abstract string Requirement { get; }

    public abstract JsonNode DefaultJson { get; }

    public abstract bool Accepts(JsonNode? value);
}
