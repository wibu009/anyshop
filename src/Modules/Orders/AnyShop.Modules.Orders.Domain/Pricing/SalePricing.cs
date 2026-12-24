using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Domain.Pricing;

/// <summary>The only place that calculates what a sale costs (rule 1.3).</summary>
public static class SalePricing
{
    /// <summary>Keeps the calculation far away from the limits of <see cref="decimal"/>.</summary>
    private const decimal MaxTotal = 10_000_000_000_000m;

    public static Result<IReadOnlyList<OrderLine>> Price(
        IReadOnlyList<PricedItem> items, Discount? orderDiscount, PricingRules rules, Currency currency)
    {
        var full = items.Select(i => currency.Round(i.UnitPrice * i.Quantity)).ToList();
        if (full.Sum() > MaxTotal)
        {
            return PricingErrors.TooLarge;
        }

        // The shop decided about its own rules already, so they do not count for what the cashier may give.
        for (var i = 0; i < items.Count; i++)
        {
            full[i] -= Math.Min(items[i].RuleDiscount, full[i]);
        }

        var lineDiscounts = items.Select((item, i) => item.Discount?.Of(full[i], currency) ?? 0).ToList();
        for (var i = 0; i < items.Count; i++)
        {
            if (lineDiscounts[i] > full[i])
            {
                return PricingErrors.DiscountTooLarge($"lines.{i}.discount", full[i]);
            }
        }

        var reduced = full.Zip(lineDiscounts, (price, discount) => price - discount).ToList();
        var subtotal = reduced.Sum();
        var discount = orderDiscount?.Of(subtotal, currency) ?? 0;
        if (discount > subtotal)
        {
            return PricingErrors.DiscountTooLarge("discount", subtotal);
        }

        // Exactly the allowed percentage on every line can be a little more in total, because each line is rounded.
        decimal Allowed(decimal price) => currency.Round(price * rules.MaxDiscountPercent / 100);
        if (lineDiscounts.Sum() + discount > Math.Max(Allowed(full.Sum()), full.Sum(Allowed)))
        {
            return PricingErrors.DiscountOverLimit(rules.MaxDiscountPercent);
        }

        var lines = new List<OrderLine>();
        var before = 0m;
        for (var i = 0; i < items.Count; i++)
        {
            var share = Proration.Between(discount, before, before + reduced[i], subtotal, currency);
            before += reduced[i];
            lines.Add(OrderLine.Create(i + 1, items[i], items[i].RuleDiscount + lineDiscounts[i], share, reduced[i] - share, rules.PricesIncludeTax, currency));
        }

        return lines;
    }
}
