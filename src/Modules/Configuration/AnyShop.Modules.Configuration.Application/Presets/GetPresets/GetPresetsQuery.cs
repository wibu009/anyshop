using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Presets.GetPresets;

public sealed record GetPresetsQuery : IQuery<IReadOnlyList<PresetResponse>>;

public sealed record PresetResponse(string Key, string Name, string Description);
