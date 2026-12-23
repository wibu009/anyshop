using AnyShop.Common.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using ModelContextProtocol.Server;

namespace AnyShop.Modules.Configuration.Presentation.Mcp;

/// <summary>
/// The MCP server for AI assistants. It accepts only the key of an AI assistant, never a browser session, and
/// that key opens nothing else.
/// </summary>
internal sealed class McpEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) => api.MapMcp("/mcp").RequireAuthorization(McpAccess.Policy);
}
