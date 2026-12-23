using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Versions.GetConfiguration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Versions;

internal sealed class GetConfigurationEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration", async (IQueryHandler<GetConfigurationQuery, ConfigurationResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetConfigurationQuery(), ct)).ToOk());
}
