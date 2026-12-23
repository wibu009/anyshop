using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Returns.ReturnGoods;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="AllowLate">Accept the goods although the time to return them is over.</param>
[Requires(Permission.TakeReturns)]
public sealed record ReturnGoodsCommand(
    Guid Id, Guid OrderId, List<ReturnLineInput>? Lines, Guid? CashShiftId = null, bool AllowLate = false)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"return:{Id}";
}
