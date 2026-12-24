namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Addresses in the web shop.</summary>
/// <param name="WebUrl">Where the web app runs.</param>
public sealed record WebLinks(Uri WebUrl)
{
    /// <summary>
    /// Where a customer comes back to after paying. The secret of the order is not in it, because the gateway sees the
    /// address. The browser still knows the secret.
    /// </summary>
    public Uri PaidOrder(string number) => new(WebUrl, $"/paid/{number}");
}
