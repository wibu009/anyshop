using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Application.Drafts.CreateDraft;

namespace AnyShop.Modules.Configuration.Application.Presets.DraftPreset;

internal sealed class DraftPresetCommandHandler(PresetLibrary library, ICommandHandler<CreateDraftCommand, Guid> drafts)
    : ICommandHandler<DraftPresetCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DraftPresetCommand command, CancellationToken ct) =>
        library.Presets.FirstOrDefault(p => p.Key == command.Key) is { } preset
            ? await drafts.HandleAsync(new CreateDraftCommand($"Set up: {preset.Name}", [.. preset.Changes]), ct)
            : Error.NotFound("This preset does not exist.");
}
