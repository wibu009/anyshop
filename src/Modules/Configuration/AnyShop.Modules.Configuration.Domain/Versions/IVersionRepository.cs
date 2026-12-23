namespace AnyShop.Modules.Configuration.Domain.Versions;

public interface IVersionRepository
{
    Task<ConfigurationVersion> GetCurrentAsync(CancellationToken ct);
    Task<ConfigurationVersion?> FindAsync(int number, CancellationToken ct);
    Task<bool> AnyAsync(CancellationToken ct);
    void Add(ConfigurationVersion version);
}
