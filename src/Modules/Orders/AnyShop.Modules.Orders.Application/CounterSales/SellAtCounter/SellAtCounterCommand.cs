using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="ExpectedTotal">The total the customer saw. The sale fails if the server's total differs (rule 5.10).</param>
/// <param name="CashShiftId">Only needed if several shifts are open at the location.</param>
/// <param name="ConfirmedRules">The rules of the shop that the cashier confirmed.</param>
/// <param name="CashReceived">What the customer handed over. The receipt shows it with the change.</param>
/// <param name="Transfer">What the customer sent to the bank account instead of paying cash.</param>
/// <param name="GiftCards">What gift cards pay of it.</param>
/// <param name="Points">How many points the customer uses. The expected total is without them.</param>
/// <param name="CustomerId">Who buys it, if the shop knows.</param>
/// <param name="Code">Makes the sale cheaper, if a rule of the shop knows it.</param>
/// <param name="TabId">The tab whose lines are paid with it (rule 5.22).</param>
/// <param name="RepairId">A repair that is ready. The customer pays for it and takes the thing along (rule 7.12).</param>
/// <param name="PaidLater">The part of the total that this customer pays another time. The rest is paid now.</param>
[Requires(Permission.Sell)]
public sealed record SellAtCounterCommand(
    Guid Id, Guid LocationId, List<SaleLine>? Lines, decimal? ExpectedTotal, Discount? Discount = null, string? DiscountReason = null,
    Guid? CashShiftId = null, decimal? CashReceived = null, List<ConfirmedRule>? ConfirmedRules = null,
    TransferPart? Transfer = null, Guid? CustomerId = null, decimal? PaidLater = null, string? Code = null, Guid? TabId = null,
    List<CardPart>? GiftCards = null, long? Points = null, Guid? RepairId = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}
