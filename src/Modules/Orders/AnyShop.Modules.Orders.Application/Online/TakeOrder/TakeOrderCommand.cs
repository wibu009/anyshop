using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Online.TakeOrder;

/// <summary>A customer called or wrote a message, and somebody of the shop writes the order down (rule 5.20).</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="Deposit">What the customer pays in advance, if it is not everything (rule 5.25).</param>
/// <param name="WaitsFor">The last day that the page showed for goods that are not there yet (rule 5.26).</param>
/// <param name="TrackingToken">The secret for the customer's link. The page of the staff makes it and shows the link once.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record TakeOrderCommand(
    Guid Id, List<CartLine>? Lines, DeliveryMethod? Delivery, PaymentChoice? Payment, ContactInput? Contact, string? TrackingToken, decimal? ExpectedTotal,
    OrderSource? Source, Discount? Discount = null, string? DiscountReason = null, List<ConfirmedRule>? ConfirmedRules = null, string? Code = null, decimal? Deposit = null, DateOnly? WaitsFor = null)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}
