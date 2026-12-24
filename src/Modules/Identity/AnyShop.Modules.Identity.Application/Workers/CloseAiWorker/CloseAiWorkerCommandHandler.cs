using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Workers;

namespace AnyShop.Modules.Identity.Application.Workers.CloseAiWorker;

internal sealed class CloseAiWorkerCommandHandler(IAiWorkerRepository workers, IAuditLog audit, TimeProvider clock) : ICommandHandler<CloseAiWorkerCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CloseAiWorkerCommand command, CancellationToken ct)
    {
        if (await workers.FindAsync(command.Id, ct) is not { } worker)
        {
            return AiWorkerErrors.NotFound;
        }

        if (worker.ClosedAt is null)
        {
            worker.Close(clock.GetUtcNow());
            audit.Record(new AuditEvent("ai-worker.closed", "AI worker", worker.Id.ToString(), $"Closed the AI worker \"{worker.Name}\""));
        }

        return worker.Id;
    }
}
