using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>For modules that show their part of the configuration as it is written.</summary>
public interface IConfigurationReader
{
    /// <summary>The published items of a section.</summary>
    Task<IReadOnlyDictionary<string, JsonObject>> GetItemsAsync(string section, CancellationToken ct);

    /// <summary>The items as they would be after publishing the draft. Null if it does not exist or is closed.</summary>
    Task<IReadOnlyDictionary<string, JsonObject>?> GetDraftItemsAsync(Guid draftId, string section, CancellationToken ct);
}
