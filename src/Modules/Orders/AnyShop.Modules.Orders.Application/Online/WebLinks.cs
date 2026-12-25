namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Addresses in the web shop.</summary>
/// <param name="WebUrl">Where the web app runs.</param>
public sealed record WebLinks(Uri WebUrl)
{
    /// <summary>
    /// Where a customer comes back to after paying. The secret of the order is not in it, because the gateway sees the
    /// address. The browser still knows the secret.
    /// </summary>
    /// <summary>With the secret behind the #, so the browser never sends it to a server on its own.</summary>
    public Uri Order(string token) => new(WebUrl, $"/order#{token}");

    /// <summary>Where a customer finds an order without the secret.</summary>
    public Uri Track => new(WebUrl, "/track");

    public Uri PaidOrder(string number) => new(WebUrl, $"/paid/{number}");
}
