using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.QuoteCart;

/// <summary>What the cart costs now, and whether everything in it can be ordered. Saves and reserves nothing.</summary>
[Public]
public sealed record QuoteCartQuery(List<CartLine>? Lines, DeliveryMethod? Delivery, string? Ward = null, string? Province = null, string Visitor = "", string? Code = null) : IQuery<CartResponse>;

/// <param name="Problems">What the customer has to change before ordering.</param>
/// <param name="Rules">What the rules of the shop did, and what the customer has to confirm.</param>
/// <param name="GatewayName">Who takes the payment if the customer pays online.</param>
/// <param name="Arrives">When the goods should be with the customer, or ready to be picked up, if the order is paid today.</param>
/// <param name="PickupAt">Where the customer can collect the order, if the shop offers it.</param>
/// <param name="AsksForPlace">A carrier brings the goods, so the customer has to choose the province and the ward from lists.</param>
/// <param name="NeedsPlace">Until then, nobody can say what the delivery costs.</param>
/// <param name="IsDeliveryFree">Free wherever it goes, so nobody has to ask.</param>
/// <param name="CodeProblem">Why the code of the customer does nothing.</param>
/// <param name="Carrier">Who said the fee and the day.</param>
/// <param name="Deposit">What the customer can pay in advance instead of everything. 0 if the shop does not offer it.</param>
/// <param name="FreeDeliveryFrom">Empty if the shop does not offer that.</param>
public sealed record CartResponse(
    string Currency, IReadOnlyList<CartLineResponse> Lines, decimal GoodsTotal, decimal Tax, bool PricesIncludeTax, decimal DeliveryFee, decimal Total,
    decimal? FreeDeliveryFrom, IReadOnlyList<DeliveryMethod> DeliveryMethods, IReadOnlyList<PaymentChoice> PaymentChoices, decimal HoursToPay,
    IReadOnlyList<string> Problems, string? GatewayName, IReadOnlyList<RuleResponse> Rules, ExpectedDays Arrives, PickupPlace? PickupAt, bool AsksForPlace,
    bool NeedsPlace, string? Carrier, bool IsDeliveryFree, string? CodeProblem = null, decimal Deposit = 0);

public sealed record PickupPlace(string Name, string? Address);

/// <param name="ExpectedOn">Not all of it is there. The rest should come on this day.</param>
/// <param name="Available">How many the customer can order at most.</param>
public sealed record CartLineResponse(
    Guid VariantId, string ProductName, string Options, decimal Quantity, decimal Available, decimal UnitPrice, decimal LineTotal, string? Note = null, UnitOfMeasure Unit = UnitOfMeasure.Piece, DateOnly? ExpectedOn = null);
