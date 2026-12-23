using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>A setting whose values have the type <typeparamref name="T"/>.</summary>
public abstract record Setting<T>(string Key, string Group, string Name, string Description, T Default)
    : SettingDefinition(Key, Group, Name, Description)
{
    public override JsonNode DefaultJson => JsonValue.Create(Default)!;

    public override bool Accepts(JsonNode? value) => TryRead(value, out _);

    public bool TryRead(JsonNode? json, out T value)
    {
        value = Default;
        return json is JsonValue node && node.TryGetValue(out T? read) && IsAllowed(value = read);
    }

    protected abstract bool IsAllowed(T value);
}
