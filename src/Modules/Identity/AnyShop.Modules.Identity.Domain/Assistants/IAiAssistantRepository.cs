namespace AnyShop.Modules.Identity.Domain.Assistants;

public interface IAiAssistantRepository
{
    Task<AiAssistant?> FindAsync(Guid id, CancellationToken ct);
    void Add(AiAssistant assistant);
}
