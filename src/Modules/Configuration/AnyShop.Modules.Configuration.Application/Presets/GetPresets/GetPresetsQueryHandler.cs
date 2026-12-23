using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Configuration.Application.Presets.GetPresets;

internal sealed class GetPresetsQueryHandler(PresetLibrary library) : IQueryHandler<GetPresetsQuery, IReadOnlyList<PresetResponse>>
{
    public Task<Result<IReadOnlyList<PresetResponse>>> HandleAsync(GetPresetsQuery query, CancellationToken ct) =>
        Task.FromResult(Result.From<IReadOnlyList<PresetResponse>>(
            [.. library.Presets.Select(p => new PresetResponse(p.Key, p.Name, p.Description))]));
}
