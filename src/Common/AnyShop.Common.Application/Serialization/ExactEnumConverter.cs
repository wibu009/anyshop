using System.Text.Json;
using System.Text.Json.Serialization;

namespace AnyShop.Common.Application.Serialization;

/// <summary>
/// Accepts only the exact name of a value. The built-in converter also takes other capital letters and lists such
/// as "Text, Number", which would mean something else than what a person reads.
/// </summary>
public sealed class ExactEnumConverter<T> : JsonConverter<T>
    where T : struct, Enum
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        return text is not null && Enum.GetNames<T>().Contains(text)
            ? Enum.Parse<T>(text)
            : throw new JsonException($"Expected one of: {string.Join(", ", Enum.GetNames<T>())}.");
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}
