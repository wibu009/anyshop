using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Returns.ReturnGoods;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="OrderLineIds">Whole lines come back until partial returns exist (milestone 3).</param>
public sealed record ReturnGoodsCommand(Guid Id, Guid OrderId, List<Guid>? OrderLineIds)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"return:{Id}";
}
