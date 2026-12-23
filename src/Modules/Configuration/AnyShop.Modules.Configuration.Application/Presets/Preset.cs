using AnyShop.Modules.Configuration.Application.Drafts;

namespace AnyShop.Modules.Configuration.Application.Presets;

/// <summary>A complete starting point for one kind of shop.</summary>
/// <param name="Changes">The same content a person could put into a draft.</param>
public sealed record Preset(string Key, string Name, string Description, IReadOnlyList<ChangeInput> Changes);
