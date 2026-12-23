using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Configuration.Domain.Versions;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Infrastructure.Versions;

internal sealed class VersionRepository(AnyShopDbContext db) : IVersionRepository
{
    private IQueryable<ConfigurationVersion> Versions => db.Set<ConfigurationVersion>().AsNoTracking();

    public Task<ConfigurationVersion> GetCurrentAsync(CancellationToken ct) => Versions.OrderByDescending(v => v.Number).FirstAsync(ct);

    public Task<ConfigurationVersion?> FindAsync(int number, CancellationToken ct) => Versions.SingleOrDefaultAsync(v => v.Number == number, ct);

    public Task<bool> AnyAsync(CancellationToken ct) => Versions.AnyAsync(ct);

    public void Add(ConfigurationVersion version) => db.Add(version);
}
