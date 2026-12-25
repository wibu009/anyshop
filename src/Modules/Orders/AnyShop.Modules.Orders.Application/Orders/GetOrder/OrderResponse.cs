using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <param name="Subtotal">The prices before discounts.</param>
/// <param name="Tax">A part of the total.</param>
/// <param name="Owed">What the shop owes the customer now.</param>
/// <param name="Customer">Who bought it at the counter, if the shop knows.</param>
/// <param name="Due">What this customer still has to pay for it.</param>
/// <param name="RefundRequests">Refunds to a bank account, which a second person approves (rule 6.6).</param>
/// <param name="Online">Only for orders from the web shop.</param>
/// <param name="Offline">Only for sales that a till made without a connection.</param>
/// <param name="Rules">What the rules of the shop did to it.</param>
/// <param name="ExchangedFrom">The order whose goods came back for this one.</param>
/// <param name="Table">Whose tab was paid with it.</param>
public sealed record OrderResponse(
    Guid Id, string Number, string Channel, Guid LocationId, string Status, string PaymentStatus, string FulfillmentStatus,
    string Currency, decimal Subtotal, decimal Discount, string? DiscountReason, bool PricesIncludeTax, decimal Tax, decimal Total,
    DateTimeOffset? ReturnableUntil, OrderLink? ExchangedFrom, DateTimeOffset CreatedAt, ActorResponse Actor,
    IReadOnlyList<OrderLineResponse> Lines, IReadOnlyList<PaymentResponse> Payments,
    IReadOnlyList<RefundResponse> Refunds, IReadOnlyList<ReturnResponse> Returns,
    OnlineOrderResponse? Online, OfflineOrigin? Offline, IReadOnlyList<RuleResponse> Rules,
    decimal Owed, IReadOnlyList<RefundRequestResponse> RefundRequests, OrderCustomer? Customer, decimal Due, string? Table, OrderPoints? Points);

/// <param name="Spent">What the customer used, and what it took off the price.</param>
/// <param name="Earned">What they got for it, without what went away with returned goods.</param>
/// <param name="Balance">What they have now.</param>
public sealed record OrderPoints(long Spent, decimal Discount, long Earned, long Balance);

public sealed record OrderCustomer(Guid Id, string Name);

/// <summary>Where a sale without a connection happened. The person is who the till says, and the server cannot check it.</summary>
public sealed record OfflineOrigin(string Till, ActorResponse SoldBy, DateTimeOffset ReceivedAt);
