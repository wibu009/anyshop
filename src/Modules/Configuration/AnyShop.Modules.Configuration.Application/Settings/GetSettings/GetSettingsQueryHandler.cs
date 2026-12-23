using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Settings.GetSettings;

internal sealed class GetSettingsQueryHandler(PublishedConfiguration configuration, IEnumerable<SettingDefinition> settings)
    : IQueryHandler<GetSettingsQuery, IReadOnlyList<SettingResponse>>
{
    public async Task<Result<IReadOnlyList<SettingResponse>>> HandleAsync(GetSettingsQuery query, CancellationToken ct)
    {
        var snapshot = await configuration.GetAsync(ct);
        return Result.From<IReadOnlyList<SettingResponse>>(
        [
            .. settings.Select(s =>
            {
                var value = SettingsSection.Value(snapshot, s);
                return new SettingResponse(s.Key, s.Group, s.Name, s.Description, s.Requirement,
                    s.Accepts(value) ? value!.DeepClone() : s.DefaultJson, s.DefaultJson, (s as ChoiceSetting)?.Choices);
            }),
        ]);
    }
}
