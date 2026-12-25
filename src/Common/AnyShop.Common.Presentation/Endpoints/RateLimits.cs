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

    /// <summary>What a page is about. The web server asks for every page that somebody opens, so all visitors share this one.</summary>
    public const string PageHead = "page-head";

    /// <summary>Placing or cancelling an order.</summary>
    public const string Order = "public-order";

    /// <summary>Anything where trying many values could reveal something.</summary>
    public const string Guess = "public-guess";

    /// <summary>Messages of a payment gateway, which come from a few addresses for all customers.</summary>
    public const string Gateway = "gateway";

    /// <summary>The menu for guests at the tables of a café, and what they send. They all use its Wi-Fi and so one address.</summary>
    public const string Table = "public-table";

    /// <summary>Whether the counter has answered. Every waiting phone asks a few times in a minute.</summary>
    public const string TableAnswer = "public-table-answer";

    /// <summary>Signing in. Several tills of one shop can share an address.</summary>
    public const string SignIn = "sign-in";
}
