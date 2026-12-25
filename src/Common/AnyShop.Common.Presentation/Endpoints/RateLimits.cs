namespace AnyShop.Common.Presentation.Endpoints;

/// <summary>
/// Names of the limits for requests without an account. They count per address, so one visitor cannot slow down the
/// shop, guess order numbers or reserve the stock.
/// </summary>
public static class RateLimits
{
    /// <summary>Looking around: many small requests are normal.</summary>
    public const string Read = "public-read";

    /// <summary>Pictures. One page can show many.</summary>
    public const string Picture = "public-picture";

    /// <summary>Placing or cancelling an order.</summary>
    public const string Order = "public-order";

    /// <summary>Anything where trying many values could reveal something.</summary>
    public const string Guess = "public-guess";

    /// <summary>Messages of a payment gateway, which come from a few addresses for all customers.</summary>
    public const string Gateway = "gateway";

    /// <summary>Guests at the tables of a café, who all use its Wi-Fi and so one address.</summary>
    public const string Table = "public-table";

    /// <summary>Signing in. Several tills of one shop can share an address.</summary>
    public const string SignIn = "sign-in";
}
