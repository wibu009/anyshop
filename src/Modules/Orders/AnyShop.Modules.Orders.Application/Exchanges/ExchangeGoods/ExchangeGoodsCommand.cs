using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Returns;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Exchanges.ExchangeGoods;

/// <summary>A return and a new sale with one amount to collect or refund (rule 7.4).</summary>
/// <param name="Id">Chosen by the client. The return and the new order both get this ID.</param>
/// <param name="OrderId">The order that the returned goods come from.</param>
/// <param name="ReturnedLines">What the customer brings back.</param>
/// <param name="Lines">What the customer takes instead.</param>
/// <param name="ExpectedDifference">What the customer was told to pay, or to get back if it is negative.</param>
/// <param name="ConfirmedRules">The rules of the shop that the cashier confirmed.</param>
/// <param name="Transfer">What the customer sent to the bank account instead of paying cash.</param>
/// <param name="LocationId">Where the customer brings the goods, if it is not the location that sold them.</param>
[Requires(Permission.TakeReturns)]
[PausedInEmergency]
public sealed record ExchangeGoodsCommand(
    Guid Id, Guid OrderId, List<ReturnLineInput>? ReturnedLines, List<SaleLine>? Lines, decimal? ExpectedDifference,
    Discount? Discount = null, string? DiscountReason = null, Guid? CashShiftId = null, decimal? CashReceived = null, bool AllowLate = false,
    List<ConfirmedRule>? ConfirmedRules = null, TransferPart? Transfer = null, Guid? LocationId = null, List<CardPart>? GiftCards = null)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}
