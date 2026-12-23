using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Presets.DraftPreset;
using AnyShop.Modules.Configuration.Presentation.Drafts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Configuration.Presentation.Presets;

internal sealed class DraftPresetEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapPost("/configuration/presets/{key}/draft", (
            string key, ICommandHandler<DraftPresetCommand, Guid> handler, IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct) =>
            handler.HandleAsync(new DraftPresetCommand(key), ct).ToDraftAsync(drafts, ct));
}
