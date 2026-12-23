namespace AnyShop.Modules.Configuration.Domain.Drafts;

public interface IDraftRepository
{
    Task<Draft?> FindAsync(Guid id, CancellationToken ct);
    void Add(Draft draft);
}
