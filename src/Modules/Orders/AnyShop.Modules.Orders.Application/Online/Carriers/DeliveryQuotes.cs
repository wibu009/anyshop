using System.Security.Cryptography;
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
internal sealed record QuoteNote(DeliveryQuote? Quote);

/// <summary>
/// Asks the carriers what a delivery costs. The answer is written down for a while: the customer orders with the fee that was on
/// the screen, and the transaction that saves the order never waits for a carrier.
/// </summary>
internal sealed class DeliveryQuotes(IReadDb db, CarrierAccounts accounts, ITemporaryNotes notes, ISettings settings)
{
    private const string Kind = "delivery-quote";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>A carrier that does not answer now may answer soon.</summary>
    private static readonly TimeSpan LifetimeOfNothing = TimeSpan.FromMinutes(2);

    /// <summary>The customer waits for it.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(6);

    /// <summary>Somebody who tries all addresses of the country must not use up the account of the shop.</summary>
    private const int MostQuestions = 600;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    /// <summary>The carriers that the web shop asks.</summary>
    public async Task<IReadOnlyList<CarrierLink>> GetCarriersAsync(CancellationToken ct) =>
        await db.Query<CarrierLink>().Where(c => c.IsForCheckout && c.RemovedAt == null).OrderBy(c => c.Name).ToListAsync(ct);

    /// <summary>What was written down. It asks nobody.</summary>
    /// <returns>Null if nobody asked for this parcel lately.</returns>
    public async Task<QuoteNote?> FindAsync(IReadOnlyList<CarrierLink> carriers, Destination to, ParcelBox box, decimal value, CancellationToken ct) =>
        await notes.FindLatestAsync(Kind, KeyOf(carriers, to, box, value), ct) is { Text: { } text } ? JsonSerializer.Deserialize<QuoteNote>(text) : null;

    /// <summary>The best offer, from the notes or from the carriers. It must run outside a transaction.</summary>
    public async Task<QuoteNote> AskAsync(IReadOnlyList<CarrierLink> carriers, Destination to, ParcelBox box, decimal value, CancellationToken ct)
    {
        if (await FindAsync(carriers, to, box, value, ct) is { } known)
        {
            return known;
        }

        if (!await notes.MayTryAsync("delivery-questions", "shop", MostQuestions, Window, ct))
        {
            return new QuoteNote(null);
        }

        // Nobody has a name yet while looking at the fee.
        var parcel = new Parcel("quote", new Receiver("Customer", "0987654321", "1", to.Ward, to.Province), box, 0, value, MayOpen: false, Note: null, [new ParcelItem("Goods", "", 1, value)]);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Patience);
        var offers = await Task.WhenAll(carriers.Select(async link =>
            accounts.Find(link.Provider) is { } carrier && accounts.Open(link) is { } account && (await carrier.QuoteAsync(account, parcel, limit.Token)).Value is { } quote
                ? new DeliveryQuote(link.Id, link.Name, quote.Fee, quote.ArriveOn) : null));
        ct.ThrowIfCancellationRequested();
        var note = new QuoteNote(offers.OfType<DeliveryQuote>().OrderBy(q => q.Fee).ThenBy(q => q.ArriveOn ?? DateOnly.MaxValue).FirstOrDefault());
        await notes.AddAsync(Kind, KeyOf(carriers, to, box, value), JsonSerializer.Serialize(note), note.Quote is null ? LifetimeOfNothing : Lifetime, most: 5, ct);
        return note;
    }

    /// <summary>The box for these goods, from what they weigh and what the shop usually takes.</summary>
    public async Task<ParcelBox> PackAsync(IEnumerable<(VariantInfo Variant, decimal Quantity)> goods, CancellationToken ct)
    {
        var usual = await settings.GetAsync(WebShop.PieceWeight, ct);
        var weight = goods.Sum(g => (g.Variant.Weight ?? usual) * g.Quantity);
        return new ParcelBox((int)Math.Clamp(Math.Ceiling(weight), 1, Variants.MaxWeight), (int)await settings.GetAsync(WebShop.ParcelLength, ct),
            (int)await settings.GetAsync(WebShop.ParcelWidth, ct), (int)await settings.GetAsync(WebShop.ParcelHeight, ct));
    }

    private static string KeyOf(IReadOnlyList<CarrierLink> carriers, Destination to, ParcelBox box, decimal value) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Carriers = carriers.Select(c => c.Id).Order(), to, box, value })));

    private static class Variants
    {
        /// <summary>One ton. No carrier takes more in a parcel, and it says so itself.</summary>
        public const decimal MaxWeight = 1_000_000;
    }
}
