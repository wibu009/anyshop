namespace AnyShop.Modules.Orders.Domain.Orders;

/// <summary>What the shop's configuration said at the moment of sale. Later changes do not affect the order (rule 9.2).</summary>
/// <param name="ReturnableUntil">Empty if goods can always come back.</param>
public sealed record SaleTerms(bool PricesIncludeTax, DateTimeOffset? ReturnableUntil);
