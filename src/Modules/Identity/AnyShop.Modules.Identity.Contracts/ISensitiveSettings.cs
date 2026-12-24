using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Contracts;

/// <summary>
/// Lets another module change something that a thief would want: the owner hears about it, and after the first sale it
/// waits 24 hours (docs/SECURITY.md).
/// </summary>
public interface ISensitiveSettings
{
    /// <param name="kind">The <see cref="ISensitiveSetting.Kind"/> that applies it.</param>
    /// <param name="summary">For the owner and the audit log. Never with a secret.</param>
    /// <param name="content">What the setting needs to apply it later. Secrets must be encrypted in it.</param>
    /// <param name="isStricter">Only takes something away from a thief, so it works at once.</param>
    /// <returns>When it takes effect, or null if it already has.</returns>
    Task<Result<SensitiveOutcome>> RequestAsync(string kind, string summary, object content, bool isStricter, CancellationToken ct);
}

public sealed record SensitiveOutcome(DateTimeOffset? WaitsUntil);

/// <summary>Applies one kind of change, when its time has come.</summary>
public interface ISensitiveSetting
{
    string Kind { get; }

    /// <param name="content">The JSON of what was asked for.</param>
    Task ApplyAsync(string content, CancellationToken ct);
}
