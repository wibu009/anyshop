namespace AnyShop.Modules.Orders.Domain.Pricing;

/// <summary>What the shop decided about prices, read from the published configuration.</summary>
/// <param name="PricesIncludeTax">Otherwise the tax is added to the price (rule 1.4).</param>
/// <param name="MaxDiscountPercent">The most that all discounts of one sale may take off together.</param>
public sealed record PricingRules(bool PricesIncludeTax, decimal MaxDiscountPercent);
