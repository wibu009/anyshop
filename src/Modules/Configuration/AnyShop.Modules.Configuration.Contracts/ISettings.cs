namespace AnyShop.Modules.Configuration.Contracts;

public interface ISettings
{
    /// <summary>The value in the published configuration, or the default if the shop did not choose one.</summary>
    Task<T> GetAsync<T>(Setting<T> setting, CancellationToken ct);
}
