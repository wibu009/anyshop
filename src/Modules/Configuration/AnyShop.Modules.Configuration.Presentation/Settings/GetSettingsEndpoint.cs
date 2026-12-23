using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Settings.GetSettings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Settings;

internal sealed class GetSettingsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/configuration/settings", async (
            IQueryHandler<GetSettingsQuery, IReadOnlyList<SettingResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSettingsQuery(), ct)).ToOk());
}
