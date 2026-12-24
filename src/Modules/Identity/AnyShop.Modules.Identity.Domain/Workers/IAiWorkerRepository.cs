namespace AnyShop.Modules.Identity.Domain.Workers;

public interface IAiWorkerRepository
{
    /// <summary>
    /// The latest state. The caller holds the lock "worker:id", so the requests of one worker take turns and none slips
    /// through between counting and locking.
    /// </summary>
    Task<AiWorker?> FindAsync(Guid id, CancellationToken ct);
    void Add(AiWorker worker);
}
