using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Versions.GetSchema;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Versions;

internal sealed class GetSchemaEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/schema", async (
            IQueryHandler<GetSchemaQuery, IReadOnlyList<SectionSchemaResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSchemaQuery(), ct)).ToOk());
}
