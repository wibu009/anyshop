namespace AnyShop.Modules.Orders.Domain.Pricing;

/// <summary>What the shop decided about prices, and what the role of the seller allows.</summary>
/// <param name="PricesIncludeTax">Otherwise the tax is added to the price (rule 1.4).</param>
/// <param name="MaxDiscountPercent">The most that all discounts of one sale may take off together.</param>
public sealed record PricingRules(bool PricesIncludeTax, decimal MaxDiscountPercent);
