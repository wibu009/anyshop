using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Behaviors;

internal sealed class TransactionBehavior<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner, IUnitOfWork unitOfWork) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct) =>
        unitOfWork.InTransactionAsync(((ITransactionalCommand)command).LockKey, () => inner.HandleAsync(command, ct), ct);
}
