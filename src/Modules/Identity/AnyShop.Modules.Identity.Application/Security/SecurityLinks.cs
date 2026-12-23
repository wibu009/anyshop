namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>Links into the web app for messages.</summary>
public sealed class SecurityLinks(Uri webUrl)
{
    /// <summary>The token is behind the #, so it never reaches a server log. The page asks before it cancels anything.</summary>
    public string Cancel(string token) => new Uri(webUrl, $"/admin/#/cancel-change/{token}").ToString();
}
