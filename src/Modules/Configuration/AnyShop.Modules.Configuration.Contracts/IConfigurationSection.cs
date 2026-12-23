using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>
/// One part of the shop's configuration, such as product types. The module that uses it implements it, so the
/// configuration module never needs to know what is being configured. An item is a JSON object with a stable key.
/// </summary>
public interface IConfigurationSection
{
    /// <summary>The name in drafts and published versions, for example <c>productTypes</c>.</summary>
    string Name { get; }

    string Description { get; }

    /// <summary>JSON Schema of one item, for the people and AI assistants that write drafts.</summary>
    JsonObject ItemSchema { get; }

    /// <summary>The items in use before the first version was published.</summary>
    Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct);

    /// <summary>
    /// Keeps other requests from adding records that depend on the changing items until the transaction ends.
    /// </summary>
    Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct);

    /// <summary>Checks the whole section as it would be after publishing, including the records that already use it.</summary>
    Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct);

    /// <summary>
    /// Puts valid items into use. Items that are gone stop being offered, but records that use them keep working.
    /// The caller saves the changes.
    /// </summary>
    Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct);
}
