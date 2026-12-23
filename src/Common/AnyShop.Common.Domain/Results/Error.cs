using System.Collections.ObjectModel;

namespace AnyShop.Common.Domain.Results;

/// <summary>An expected refusal. The message is shown to the user.</summary>
public sealed record Error(string Code, string Message, ErrorType Type)
{
    /// <summary>Messages per input field, if the input itself is wrong.</summary>
    public IReadOnlyDictionary<string, string> Fields { get; private init; } = ReadOnlyDictionary<string, string>.Empty;

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error NotFound(string message) => new("not_found", message, ErrorType.NotFound);

    public static Error Forbidden(string message) => new("forbidden", message, ErrorType.Forbidden);

    public static Error Invalid(string code, string message) => new(code, message, ErrorType.Invalid);

    public static Error InvalidField(string field, string message) =>
        InvalidFields(new Dictionary<string, string> { [field] = message });

    public static Error InvalidFields(IReadOnlyDictionary<string, string> fields) =>
        new("invalid_input", string.Join(" ", fields.Values.Distinct()), ErrorType.Invalid) { Fields = fields };
}
