using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Storefront.Application.Media;
using AnyShop.Modules.Storefront.Application.Media.AddMedia;
using AnyShop.Modules.Storefront.Application.Media.ChangeMedia;
using AnyShop.Modules.Storefront.Application.Media.DeleteMedia;
using AnyShop.Modules.Storefront.Application.Media.GetMedia;
using AnyShop.Modules.Storefront.Application.Media.GetMediaContent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Storefront.Presentation;

internal sealed class MediaEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/media", async (Guid? before, IQueryHandler<GetMediaQuery, IReadOnlyList<MediaResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetMediaQuery(before), ct)).ToOk());

        // The body is the picture itself. The limit for all requests also holds here.
        api.MapPost("/media", async (
            HttpRequest request, string? description, ICommandHandler<AddMediaCommand, MediaResponse> handler, CancellationToken ct) =>
        {
            using var bytes = new MemoryStream();
            await request.Body.CopyToAsync(bytes, ct);
            return (await handler.HandleAsync(new AddMediaCommand(bytes.ToArray(), description), ct)).ToOk();
        });
        api.MapPut("/media/{id:guid}", async (
            Guid id, ChangeRequest body, ICommandHandler<ChangeMediaCommand, MediaResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangeMediaCommand(id, body.Description, body.IsArchived), ct)).ToOk());
        api.MapPost("/media/{id:guid}/delete", async (Guid id, ICommandHandler<DeleteMediaCommand, MediaResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new DeleteMediaCommand(id), ct)).ToOk());
        api.MapGet("/web-shop/media/{id:guid}", async (
            Guid id, HttpResponse response, IQueryHandler<GetMediaContentQuery, MediaContentResponse> handler, CancellationToken ct) =>
        {
            var content = await handler.HandleAsync(new GetMediaContentQuery(id), ct);
            if (!content.IsSuccess)
            {
                return content.ToOk();
            }

            // The content of an ID never changes, but a deleted picture should be gone within a day. The other two keep a browser from reading it as anything but a picture.
            response.Headers.CacheControl = "public, max-age=86400";
            response.Headers.XContentTypeOptions = "nosniff";
            response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
            return TypedResults.Bytes(content.Value.Bytes, content.Value.ContentType);
        }).AllowAnonymous().RequireRateLimiting(RateLimits.Picture);
    }

    private sealed record ChangeRequest(string? Description, bool IsArchived);
}
