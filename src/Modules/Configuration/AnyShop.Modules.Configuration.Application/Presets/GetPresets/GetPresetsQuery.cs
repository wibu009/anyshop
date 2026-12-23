using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Presets.GetPresets;

[Requires(Permission.PrepareConfiguration)]
public sealed record GetPresetsQuery : IQuery<IReadOnlyList<PresetResponse>>;

public sealed record PresetResponse(string Key, string Name, string Description);
