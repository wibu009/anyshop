using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using System.Text.Json;

namespace AnyShop.Modules.Configuration.Application.Presets.GetPresets;

[Requires(Permission.PrepareConfiguration)]
public sealed record GetPresetsQuery : IQuery<IReadOnlyList<PresetResponse>>;

/// <param name="Theme">The theme that the preset sets, for a small picture of it.</param>
/// <param name="Home">The start page that the preset sets.</param>
public sealed record PresetResponse(string Key, PresetKind Kind, string Name, string Description, JsonElement? Theme, JsonElement? Home);
