using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.PlaceOrder;

/// <summary>A guest orders in the web shop. The order holds its goods from this moment (rule 5.3).</summary>
/// <param name="Id">Chosen by the browser, so it can repeat the command safely (rule 5.9).</param>
/// <param name="TrackingToken">A secret that the browser makes. See <see cref="Online.TrackingToken"/>.</param>
/// <param name="ExpectedTotal">The total the customer saw (rule 5.10).</param>
/// <param name="Code">Makes the order cheaper, if a rule of the shop knows it.</param>
/// <param name="Visitor">The network that asks. The server fills it in.</param>
/// <param name="Deposit">What the customer pays in advance, if it is not everything (rule 5.25).</param>
/// <param name="WaitsFor">The last day that the customer saw for goods that are not there yet (rule 5.26).</param>
/// <param name="ConfirmedRules">The rules of the shop that the customer confirmed.</param>
[Public]
public sealed record PlaceOrderCommand(
    Guid Id, List<CartLine>? Lines, DeliveryMethod? Delivery, PaymentChoice? Payment, ContactInput? Contact, string? TrackingToken,
    decimal? ExpectedTotal, List<ConfirmedRule>? ConfirmedRules = null, string? Code = null, string Visitor = "", decimal? Deposit = null, DateOnly? WaitsFor = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}
