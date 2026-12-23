using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Presets.DraftPreset;

/// <summary>Puts a preset into a new draft.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record DraftPresetCommand(string Key) : ICommand<Guid>;
