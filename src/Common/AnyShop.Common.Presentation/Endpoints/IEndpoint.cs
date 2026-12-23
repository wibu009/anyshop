using Microsoft.AspNetCore.Routing;

namespace AnyShop.Common.Presentation.Endpoints;

/// <summary>One HTTP endpoint. It translates between HTTP and a command or query, and nothing else.</summary>
public interface IEndpoint
{
    void Map(IEndpointRouteBuilder api);
}
