using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Storefront.Application.Design.GetDesignFields;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Application.Front.GetFront;
using AnyShop.Modules.Storefront.Application.Front.GetFrontPage;
using AnyShop.Modules.Storefront.Application.Front.OpenSharedDraft;
using AnyShop.Modules.Storefront.Application.Front.PreviewFront;
using AnyShop.Modules.Storefront.Application.Front.ShareDraft;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Storefront.Presentation;

internal sealed class FrontEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        var shop = api.MapGroup("/web-shop").AllowAnonymous().RequireRateLimiting(RateLimits.Read);
        shop.MapGet("/", async (bool? order, IQueryHandler<GetFrontQuery, FrontResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetFrontQuery(order ?? false), ct)).ToOk());
        shop.MapGet("/pages/{key}", async (string key, IQueryHandler<GetFrontPageQuery, FrontPageResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetFrontPageQuery(key), ct)).ToOk());
        shop.MapPost("/shared-draft", async (OpenSharedDraftQuery query, IQueryHandler<OpenSharedDraftQuery, OpenedDraftResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk());
        api.MapPost("/design/drafts/{id:guid}/link", async (Guid id, WebAddress web, IQueryHandler<ShareDraftQuery, SharedDraftResponse> handler, CancellationToken ct) =>
        {
            var shared = await handler.HandleAsync(new ShareDraftQuery(id), ct);
            return shared.IsSuccess ? TypedResults.Ok(new { address = web.OfSharedDraft(shared.Value.Token), shared.Value.EndsAt }) : ApiResults.Problem(shared.Error);
        });
        api.MapGet("/design/fields", async (IQueryHandler<GetDesignFieldsQuery, DesignFieldsResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetDesignFieldsQuery(), ct)).ToOk());
        api.MapGet("/design/drafts/{id:guid}", async (Guid id, IQueryHandler<PreviewFrontQuery, FrontPreviewResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PreviewFrontQuery(id), ct)).ToOk());
    }
}
