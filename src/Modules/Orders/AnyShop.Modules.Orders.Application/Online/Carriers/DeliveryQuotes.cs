using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.Carriers;

/// <summary>What the best connected carrier asks for a parcel.</summary>
/// <param name="ArriveOn">If the goods left the shop today.</param>
internal sealed record DeliveryQuote(Guid CarrierId, string Carrier, decimal Fee, DateOnly? ArriveOn);

/// <summary>Where the customer wants the goods.</summary>
internal sealed record Destination(string Ward, string Province);

/// <param name="Quote">Empty if no carrier could say anything. Then the settings of the shop count.</param>
internal sealed record QuoteNote(DeliveryQuote? Quote, DateTimeOffset At);

/// <summary>
/// Asks the carriers what a delivery costs. The answer is written down for a while: the customer orders with the fee that was on
/// the screen, and the transaction that saves the order never waits for a carrier.
/// </summary>
internal sealed class DeliveryQuotes(IReadDb db, CarrierAccounts accounts, ITemporaryNotes notes, ISettings settings, TimeProvider clock)
{
    private const string Kind = "delivery-quote";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>A carrier that does not answer now may answer soon. An order can still use the fee of the shop that was on the screen.</summary>
    private static readonly TimeSpan PauseAfterNothing = TimeSpan.FromMinutes(2);

    /// <summary>The customer waits for it.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(6);

    /// <summary>Somebody who tries all addresses of the country must not use up the account of the shop.</summary>
    private const int MostQuestions = 600;

    /// <summary>Many customers of a mobile network can share one address.</summary>
    private const int MostOfOneAddress = 120;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    /// <summary>The carriers that the web shop asks.</summary>
    public async Task<IReadOnlyList<CarrierLink>> GetCarriersAsync(CancellationToken ct) =>
        await db.Query<CarrierLink>().Where(c => c.IsForCheckout && c.RemovedAt == null).OrderBy(c => c.Name).ToListAsync(ct);

    /// <summary>What was written down. It asks nobody.</summary>
    /// <returns>Null if nobody asked for this parcel lately.</returns>
    public async Task<QuoteNote?> FindAsync(IReadOnlyList<CarrierLink> carriers, Destination to, ParcelBox box, decimal value, CancellationToken ct) =>
        await notes.FindLatestAsync(Kind, KeyOf(carriers, to, box, value), ct) is { Text: { } text } ? JsonSerializer.Deserialize<QuoteNote>(text) : null;

    /// <summary>The best offer, from the notes or from the carriers. It must run outside a transaction.</summary>
    /// <param name="visitor">The address that asks.</param>
    /// <returns>Null if this visitor asked too often.</returns>
    public async Task<QuoteNote?> AskAsync(IReadOnlyList<CarrierLink> carriers, Destination to, ParcelBox box, decimal value, string visitor, CancellationToken ct)
    {
        if (await FindAsync(carriers, to, box, value, ct) is { } known && (known.Quote is not null || clock.GetUtcNow() - known.At < PauseAfterNothing))
        {
            return known;
        }

        // The address itself is nobody's business.
        if (!await notes.MayTryAsync("delivery-questions", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(visitor))), MostOfOneAddress, Window, ct))
        {
            return null;
        }

        if (!await notes.MayTryAsync("delivery-questions", "shop", MostQuestions, Window, ct))
        {
            // Everybody can still order, with the fee of the shop.
            return await WriteAsync(null);
        }


        // Nobody has a name yet while looking at the fee.
        var parcel = new Parcel("quote", new Receiver("Customer", "0987654321", "1", to.Ward, to.Province), box, 0, Rounded(value), MayOpen: false, Note: null, [new ParcelItem("Goods", "", 1, Rounded(value))]);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Patience);
        var offers = await Task.WhenAll(carriers.Select(async link =>
            accounts.Find(link.Provider) is { } carrier && accounts.Open(link) is { } account && (await carrier.QuoteAsync(account, parcel, limit.Token)).Value is { } quote
                ? new DeliveryQuote(link.Id, link.Name, quote.Fee, quote.ArriveOn) : null));
        ct.ThrowIfCancellationRequested();
        return await WriteAsync(offers.OfType<DeliveryQuote>().OrderBy(q => q.Fee).ThenBy(q => q.ArriveOn ?? DateOnly.MaxValue).FirstOrDefault());

        async Task<QuoteNote> WriteAsync(DeliveryQuote? quote)
        {
            var note = new QuoteNote(quote, clock.GetUtcNow());
            await notes.AddAsync(Kind, KeyOf(carriers, to, box, value), JsonSerializer.Serialize(note), Lifetime, most: 5, ct);
            return note;
        }
    }

    /// <summary>Carts of about the same value share an answer. The insurance hardly changes with it.</summary>
    private static decimal Rounded(decimal value) => Math.Ceiling(value / 10_000) * 10_000;

    /// <summary>The box for these goods, from what they weigh and what the shop usually takes.</summary>
    public async Task<ParcelBox> PackAsync(IEnumerable<(Guid VariantId, decimal Quantity)> goods, IReadOnlyDictionary<Guid, VariantInfo> variants, CancellationToken ct)
    {
        var usual = await settings.GetAsync(WebShop.PieceWeight, ct);
        var weight = goods.Sum(g => WeightOf(variants[g.VariantId]) * g.Quantity);
        return new ParcelBox((int)Math.Clamp(Math.Ceiling(weight), 1, Variants.MaxWeight), (int)await settings.GetAsync(WebShop.ParcelLength, ct),
            (int)await settings.GetAsync(WebShop.ParcelWidth, ct), (int)await settings.GetAsync(WebShop.ParcelHeight, ct));

        // A box that nobody has weighed weighs what is in it.
        decimal WeightOf(VariantInfo variant) => variant.Weight ?? (variant is { IsBundle: true, Recipe.Count: > 0 } ? variant.Recipe.Sum(p => p.Amount * (variants.GetValueOrDefault(p.VariantId)?.Weight ?? usual)) : usual);
    }

    private static string KeyOf(IReadOnlyList<CarrierLink> carriers, Destination to, ParcelBox box, decimal value) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Carriers = carriers.Select(c => c.Id).Order(), to, box, Value = Rounded(value) })));

    private static class Variants
    {
        /// <summary>One ton. No carrier takes more in a parcel, and it says so itself.</summary>
        public const decimal MaxWeight = 1_000_000;
    }
}
