namespace AnyShop.Modules.Configuration.Domain.Drafts;

public interface IDraftRepository
{
    Task<Draft?> FindAsync(Guid id, CancellationToken ct);
    Task<int> CountOpenAsync(Guid createdById, CancellationToken ct);
    void Add(Draft draft);
}
