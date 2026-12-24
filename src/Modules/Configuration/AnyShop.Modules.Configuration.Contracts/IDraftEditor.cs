using System.Text.Json;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>For modules that change a draft in small steps. Nothing in the shop changes until a person publishes it.</summary>
public interface IDraftEditor
{
    /// <summary>Everything that changes drafts takes turns with this key.</summary>
    const string LockKey = "configuration";

    /// <returns>Null if there is no such draft.</returns>
    Task<DraftState?> FindAsync(Guid draftId, CancellationToken ct);

    /// <summary>Makes a new revision of an open draft. Must run in a transaction with <see cref="LockKey"/>.</summary>
    /// <param name="revision">The revision that the author has read.</param>
    /// <param name="sections">What the author may change. Empty for everything.</param>
    Task<Result<DraftState>> EditAsync(Guid draftId, int revision, IReadOnlyList<ItemEdit>? edits, IReadOnlyCollection<string> sections, CancellationToken ct);
}

public sealed record DraftState(Guid Id, string Title, int Revision, bool IsOpen);

/// <param name="Path">Which part of the item, such as <c>blocks/2/title</c>. Empty for the whole item.</param>
/// <param name="Value">The new value, or null to remove the part.</param>
public sealed record ItemEdit(string? Section, string? Key, string? Path, JsonElement? Value);
