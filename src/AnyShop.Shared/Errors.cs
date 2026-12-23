using Microsoft.AspNetCore.Http;

namespace AnyShop.Shared;

/// <summary>A request the business rules reject. The message is shown to the user.</summary>
public sealed class RuleException(string code, string message, int status = StatusCodes.Status409Conflict)
    : Exception(message)
{
    public string Code { get; } = code;
    public int Status { get; } = status;

    public static RuleException NotFound(string message) =>
        new("not_found", message, StatusCodes.Status404NotFound);
}

/// <summary>Input that is wrong in itself. Keys are field names, values are messages.</summary>
public sealed class InvalidInputException(IReadOnlyDictionary<string, string> errors)
    : Exception(string.Join(" ", errors.Values.Distinct()))
{
    public IReadOnlyDictionary<string, string> Errors { get; } = errors;
}

public sealed class InputChecks
{
    private readonly Dictionary<string, string> _errors = [];

    public void Fail(string field, string message) => _errors.TryAdd(field, message);

    public void That(bool ok, string field, string message)
    {
        if (!ok)
        {
            Fail(field, message);
        }
    }

    public string Text(string? value, string field, string label, int maxLength)
    {
        var text = value?.Trim() ?? "";
        That(text.Length > 0, field, $"{label} is required.");
        That(text.Length <= maxLength, field, $"{label} can have at most {maxLength} characters.");
        return text;
    }

    public void ThrowIfAny()
    {
        if (_errors.Count > 0)
        {
            throw new InvalidInputException(_errors);
        }
    }
}
