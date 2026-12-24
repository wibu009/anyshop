using AnyShop.Modules.Configuration.Application.Drafts;

namespace AnyShop.Modules.Configuration.Application.Presets;

/// <summary>A complete starting point for one kind of shop, for its look, or for its start page.</summary>
/// <param name="Kind">A whole shop, only a look for the web shop, or only its start page.</param>
/// <param name="Changes">The same content a person could put into a draft.</param>
public sealed record Preset(string Key, PresetKind Kind, string Name, string Description, IReadOnlyList<ChangeInput> Changes);

public enum PresetKind
{
    Shop,
    Look,
    Page,
}
