namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Addresses in the web shop.</summary>
/// <param name="WebUrl">Where the web app runs.</param>
public sealed record WebLinks(Uri WebUrl)
{
    /// <summary>With the secret behind the #, so the browser never sends it to a server on its own.</summary>
    public Uri Order(string token) => new(WebUrl, $"/order#{token}");

    /// <summary>Where a customer finds an order without the secret.</summary>
    public Uri Track => new(WebUrl, "/track");

    /// <summary>
    /// Where a customer comes back to after paying. The secret of the order is not in it, because the gateway sees the
    /// address. The browser still knows the secret.
    /// </summary>
    public Uri PaidOrder(string number) => new(WebUrl, $"/paid/{number}");

    /// <summary>Where a marketplace sends the owner back to, with a code in the address.</summary>
    public Uri Marketplace(Guid shopId) => new(WebUrl, $"/admin/?marketplace={shopId}");
}
