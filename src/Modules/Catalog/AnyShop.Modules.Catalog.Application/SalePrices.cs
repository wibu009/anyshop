using AnyShop.Common.Domain;
using AnyShop.Modules.Storefront.Contracts;

namespace AnyShop.Modules.Catalog.Application;

/// <summary>What customers pay while an event makes something cheaper (rule 2.7). Every price of the shop goes through here.</summary>
internal sealed class SalePrices(IShopEvents events, Currency currency, TimeProvider clock)
{
    private static readonly IReadOnlyList<Offer> Nothing = [];

    /// <param name="at">Now if it is empty.</param>
    public async Task<Calculator> LoadAsync(CancellationToken ct, DateTimeOffset? at = null) => new(await events.GetSaleAsync(at ?? clock.GetUtcNow(), ct), currency);

    internal sealed class Calculator(Sale sale, Currency currency)
    {
        private readonly IReadOnlyList<Offer> _atCounter = sale.IsOnlyOnline ? Nothing : sale.Offers;

        public IReadOnlyList<Offer> Online => sale.Offers;

        public decimal AtCounter(decimal price, string kind, Guid productId) => Apply(_atCounter, price, kind, productId);

        public decimal InWebShop(decimal price, string kind, Guid productId) => Apply(sale.Offers, price, kind, productId);

        private decimal Apply(IReadOnlyList<Offer> offers, decimal price, string kind, Guid productId)
        {
            // A product wins over its kind, and a kind over everything. Of two that are alike, the better one for the customer counts.
            var best = offers.Where(o => o.ProductId is { } id ? id == productId : o.Kind is null || o.Kind == kind)
                .OrderByDescending(o => o.ProductId is not null).ThenByDescending(o => o.Kind is not null).ThenByDescending(o => o.Percent).FirstOrDefault();
            // Cheaper is not free: the smallest amount of the currency stays.
            return best is null ? price : Math.Max(currency.Round(price * (100 - best.Percent) / 100), Math.Min(price, currency.SmallestUnit));
        }
    }
}
