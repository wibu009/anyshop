using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Workers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Workers;

internal sealed class AiWorkerRepository(AnyShopDbContext db) : IAiWorkerRepository
{
    public async Task<AiWorker?> FindAsync(Guid id, CancellationToken ct)
    {
        if (await db.Set<AiWorker>().SingleOrDefaultAsync(w => w.Id == id, ct) is not { } worker)
        {
            return null;
        }

        await db.Entry(worker).ReloadAsync(ct);
        return worker;
    }

    public void Add(AiWorker worker) => db.Add(worker);
}
