namespace AnyShop.Modules.Configuration.Contracts;

public interface IFeatures
{
    /// <summary>Whether the published configuration has the feature turned on.</summary>
    Task<bool> IsEnabledAsync(string key, CancellationToken ct);
}
