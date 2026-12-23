using AnyShop.Modules.Configuration.Domain.Drafts;

namespace AnyShop.Modules.Configuration.Presentation.Mcp;

public sealed class WebLinks(Uri webUrl)
{
    public string Draft(Guid id) => new Uri(webUrl, $"#/configuration/drafts/{id}").ToString();
}
