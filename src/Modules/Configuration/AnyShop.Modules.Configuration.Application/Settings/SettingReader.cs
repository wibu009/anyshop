using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Settings;

internal sealed class SettingReader(PublishedConfiguration configuration) : ISettings
{
    public async Task<T> GetAsync<T>(Setting<T> setting, CancellationToken ct) =>
        setting.TryRead(SettingsSection.Value(await configuration.GetAsync(ct), setting), out var value) ? value : setting.Default;
}
