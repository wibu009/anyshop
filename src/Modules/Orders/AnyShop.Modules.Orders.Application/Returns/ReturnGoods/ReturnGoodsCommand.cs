using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Returns.ReturnGoods;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="RefundLater">
/// Take the goods now and pay nothing yet (rule 7.3). The order then shows what the shop owes, for example to send it to a
/// bank account.
/// </param>
/// <param name="AllowLate">Accept the goods although the time to return them is over.</param>
/// <param name="LocationId">Where the customer brings the goods, if it is not the location that sold them.</param>
/// <param name="ExpectedRefund">
/// The money for the customer that the page showed. The return fails if it is another amount by now, for example because the
/// customer paid a debt in the meantime (rule 7.9).
/// </param>
[Requires(Permission.TakeReturns)]
[PausedInEmergency]
public sealed record ReturnGoodsCommand(
    Guid Id, Guid OrderId, List<ReturnLineInput>? Lines, Guid? CashShiftId = null, bool AllowLate = false, bool RefundLater = false, Guid? LocationId = null, decimal? ExpectedRefund = null)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"return:{Id}";
}
