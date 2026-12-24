namespace AnyShop.Modules.Storefront.Application.Front;

/// <param name="Root">Where the web app runs.</param>
public sealed record WebAddress(Uri Root)
{
    /// <summary>The token is behind the #, so it reaches no server and no log.</summary>
    public string OfSharedDraft(string token, string page = "home") =>
        new Uri(Root, $"/{(page == "home" ? "" : Uri.EscapeDataString(page))}#look={token}").ToString();
}
