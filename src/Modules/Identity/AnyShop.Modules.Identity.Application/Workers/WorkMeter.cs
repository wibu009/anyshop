using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Workers;

namespace AnyShop.Modules.Identity.Application.Workers;

public interface IWorkerGate
{
    /// <summary>Counts a request of a worker before anything else happens.</summary>
    /// <returns>Null if it may not work.</returns>
    Task<AiWorker?> EnterAsync(Guid workerId, CancellationToken ct);
}

internal sealed class WorkMeter(
    IAiWorkerRepository workers, IUnitOfWork unitOfWork, SecurityMessages messages, IAuditLog audit, ICurrentAccess access, TimeProvider clock)
    : IWorkMeter, IWorkerGate
{
    public async Task<AiWorker?> EnterAsync(Guid workerId, CancellationToken ct) =>
        (await CountAsync(workerId, requests: 1, read: 0, changed: 0, ct)) is { IsSuccess: true } entered ? entered.Value : null;

    public async Task<Result> UseAsync(int read, int changed, CancellationToken ct)
    {
        var counted = await CountAsync(access.Get().Actor.Id, requests: 0, read, changed, ct);
        return counted.IsSuccess ? Result.Success : counted.Error;
    }

    private async Task<Result<AiWorker>> CountAsync(Guid workerId, int requests, int read, int changed, CancellationToken ct)
    {
        AiWorker? worker = null;
        Error? refused = null;
        // The result of the transaction is always a success, because the lock has to be saved.
        await unitOfWork.InTransactionAsync<bool>($"worker:{workerId}", async () =>
        {
            worker = await workers.FindAsync(workerId, ct);
            if (worker?.CanWork(clock.GetUtcNow()) != true)
            {
                refused = worker?.LockReason is { } earlier ? AiWorkerErrors.Locked(earlier) : AccessErrors.NotAllowed;
                return true;
            }

            if (!worker.TryUse(requests, read, changed, clock.GetUtcNow()))
            {
                refused = AiWorkerErrors.Locked(worker.LockReason!);
                // Not by a person, and the worker itself did not mean to.
                audit.Record(new AuditEvent("ai-worker.locked", "AI worker", worker.Id.ToString(), $"Locked the AI worker \"{worker.Name}\": {worker.LockReason}")
                {
                    Actor = worker.ToActor(),
                });
                await messages.TellOwnerAsync("An AI worker was locked",
                    $"The AI worker \"{worker.Name}\" is locked, because it went over a limit: {worker.LockReason}. Either its key was stolen, or it did "
                    + "something it should not. Find out what happened before you give it a new key on the page \"AI workers\".", ct);
            }

            return true;
        }, ct);
        return refused is null ? worker! : refused;
    }
}
