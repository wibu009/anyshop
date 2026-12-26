using System.Collections.Concurrent;
using System.Globalization;

namespace AnyShop.CarrierSimulator;

/// <summary>Something that customers can buy at the marketplace.</summary>
public sealed class SimulatedListing
{
    public required string ItemId { get; init; }

    /// <summary>"0" if the product has only one variant. Only Shopee does that.</summary>
    public required string ModelId { get; init; }
    public required string Title { get; init; }
    public string? Sku { get; set; }
    public decimal Price { get; init; }
    public int Stock { get; set; }
}

/// <param name="DealTotal">What all pieces cost together in a bundle deal. Only Shopee has it here.</param>
public sealed record SimulatedLine(SimulatedListing Listing, int Quantity, decimal Price, decimal PlatformDiscount = 0, decimal? DealTotal = null);

public sealed class SimulatedMarketOrder
{
    public required string Number { get; init; }
    public required IReadOnlyList<SimulatedLine> Lines { get; init; }

    /// <summary>In the words of the marketplace.</summary>
    public required string Status { get; set; }
    public string Currency { get; init; } = "VND";
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? CancelReason { get; set; }

    /// <summary>The carrier fetched the parcel then.</summary>
    public DateTimeOffset? CollectedAt { get; set; }

    /// <summary>So many pieces of the first line were taken back by the customer.</summary>
    public int TakenBack { get; set; }
    public string Note { get; init; } = "Please pack it well";
}

/// <summary>One marketplace with one shop in it. The tests change it as they need.</summary>
public sealed class SimulatedMarket(string secret, IReadOnlyList<string> stages)
{
    private int _next = 1000;

    /// <summary>What the owner enters. The key is public, because nothing here is real.</summary>
    public const string AppId = "1000123";
    public const string ServiceId = "7000123";
    public string AppSecret { get; } = secret;

    /// <summary>The way of an order, in the words of the marketplace.</summary>
    public IReadOnlyList<string> Stages { get; } = stages;
    public string ShopName { get; set; } = "Practice shop";
    public ConcurrentDictionary<(string ItemId, string ModelId), SimulatedListing> Listings { get; } = [];
    public ConcurrentDictionary<string, SimulatedMarketOrder> Orders { get; } = [];

    /// <summary>The paths of all requests with a token.</summary>
    public ConcurrentQueue<string> Requests { get; } = [];
    public string Code { get; set; } = "practice-code";
    public string Access { get; private set; } = "";
    public string Renewal { get; private set; } = "";

    /// <summary>How long a token works.</summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(4);
    public bool IsAway { get; set; }

    /// <summary>The owner took the consent back.</summary>
    public bool HasNoConsent { get; set; }

    /// <summary>The marketplace does not take the stock of this variant.</summary>
    public string? RefusedModel { get; set; }

    /// <summary>The app has no right for requests that begin like this.</summary>
    public string? ForbiddenPath { get; set; }

    /// <summary>The marketplace says that something about this product or order is wrong.</summary>
    public string? BrokenNumber { get; set; }

    /// <summary>For the tests: how long an answer takes, for example.</summary>
    public Action? OnRequest { get; set; }

    /// <summary>For the tests, which let the days go by.</summary>
    public Func<DateTimeOffset> Now { get; set; } = () => DateTimeOffset.UtcNow;

    public SimulatedListing Offer(string title, string? sku, decimal price, string? itemId = null, bool isAlone = true)
    {
        var id = Interlocked.Increment(ref _next).ToString(CultureInfo.InvariantCulture);
        var listing = new SimulatedListing { ItemId = itemId ?? id, ModelId = isAlone ? "0" : $"9{id}", Title = title, Sku = sku, Price = price };
        Listings[(listing.ItemId, listing.ModelId)] = listing;
        return listing;
    }

    /// <summary>A customer buys something, and it is paid.</summary>
    public SimulatedMarketOrder Buy(params SimulatedLine[] lines) => Buy("Please pack it well", lines);

    public SimulatedMarketOrder Buy(string note, params SimulatedLine[] lines)
    {
        foreach (var line in lines)
        {
            line.Listing.Stock = Math.Max(0, line.Listing.Stock - line.Quantity);
        }

        var order = new SimulatedMarketOrder { Number = $"{Now():yyMMdd}{Interlocked.Increment(ref _next)}", Lines = lines, Note = note, Status = Stages[0], CreatedAt = Now(), UpdatedAt = Now() };
        return Orders[order.Number] = order;
    }

    public void Move(SimulatedMarketOrder order, string status, string? reason = null) => (order.Status, order.UpdatedAt, order.CancelReason, order.CollectedAt) =
        (status, Now(), reason ?? order.CancelReason, order.CollectedAt ?? (status == Stages[1] ? Now() : null));

    /// <summary>A new pair of tokens. The old ones are over at once.</summary>
    internal (string Access, string Renewal) Grant() => (Access, Renewal) = ($"access-{Guid.NewGuid():N}", $"renewal-{Guid.NewGuid():N}");

    /// <summary>All tokens stop working, as after a change of the password there.</summary>
    public void ForgetToken() => Access = "";
}

public sealed class SimulatedMarkets
{
    public SimulatedMarket Shopee { get; } = new("practice-partner-key", ["READY_TO_SHIP", "SHIPPED", "COMPLETED", "CANCELLED", "TO_RETURN"]);
    public SimulatedMarket TikTok { get; } = new("practice-app-secret", ["AWAITING_SHIPMENT", "IN_TRANSIT", "COMPLETED", "CANCELLED"]);
}
