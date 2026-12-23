namespace AnyShop.Modules.Configuration.Presentation.Mcp;

public sealed class WebLinks(Uri webUrl)
{
    public string Draft(Guid id) => new Uri(webUrl, $"/admin/#/configuration/drafts/{id}").ToString();
}
