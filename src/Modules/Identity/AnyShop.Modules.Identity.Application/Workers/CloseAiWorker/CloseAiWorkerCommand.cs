using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Workers.CloseAiWorker;

/// <summary>Stops a worker for good. That only takes something away, so it needs no confirmation.</summary>
[OwnerOnly]
public sealed record CloseAiWorkerCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"worker:{Id}";
}
