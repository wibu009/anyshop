using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Domain;

/// <summary>Collects every mistake in the input, so the user sees them all at once.</summary>
public sealed class InputChecks
{
    /// <summary>Enough to fix the input. Without a limit, a long list of mistakes makes a much longer answer.</summary>
    private const int MaxErrors = 100;

    private readonly Dictionary<string, string> _errors = [];

    /// <summary>Null while there are no mistakes.</summary>
    public Error? Error => _errors.Count > 0 ? Results.Error.InvalidFields(_errors) : null;

    /// <summary>Keeps the first message of a field.</summary>
    public void Fail(string field, string message)
    {
        if (_errors.Count < MaxErrors)
        {
            _errors.TryAdd(field, message);
        }
    }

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
        That(!text.Contains('\0'), field, $"{label} cannot contain a NUL character.");
        That(text.Length <= maxLength, field, $"{label} can have at most {maxLength} characters.");
        return text;
    }

    /// <returns>The clean text, or null if there is none.</returns>
    public string? OptionalText(string? value, string field, string label, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : Text(value, field, label, maxLength);

    /// <summary>The items of a list in the request, or none if one of them is empty.</summary>
    public IReadOnlyList<T> Items<T>(IReadOnlyList<T>? items, string field)
    {
        if (items?.Any(item => item is null) != true)
        {
            return items ?? [];
        }

        Fail(field, "The list contains an empty item.");
        return [];
    }
}
