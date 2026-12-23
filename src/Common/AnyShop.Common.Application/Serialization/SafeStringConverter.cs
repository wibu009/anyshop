using System.Text.Json;
using System.Text.Json.Serialization;

namespace AnyShop.Common.Application.Serialization;

/// <summary>Rejects text with a NUL character, which PostgreSQL cannot store.</summary>
public sealed class SafeStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        return text is not null && text.Contains('\0') ? throw new JsonException("Text cannot contain a NUL character.") : text;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
