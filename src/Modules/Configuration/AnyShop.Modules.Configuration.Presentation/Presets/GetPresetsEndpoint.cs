using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Presets.GetPresets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Presets;

internal sealed class GetPresetsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/presets", async (
            IQueryHandler<GetPresetsQuery, IReadOnlyList<PresetResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPresetsQuery(), ct)).ToOk());
}
