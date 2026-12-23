using AnyShop.Common.Application.Data;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Common.Infrastructure.Data;

internal sealed class ReadDb(AnyShopDbContext db) : IReadDb
{
    public IQueryable<T> Query<T>()
        where T : class => db.Set<T>().AsNoTracking();
}
