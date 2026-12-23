using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Assistants;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Assistants;

internal sealed class AiAssistantRepository(AnyShopDbContext db) : IAiAssistantRepository
{
    public Task<AiAssistant?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<AiAssistant>().SingleOrDefaultAsync(a => a.Id == id, ct);

    public void Add(AiAssistant assistant) => db.Add(assistant);
}
