using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Categories;
using AnyShop.Modules.Catalog.Application.Import;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class CategoryEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/categories", async (IQueryHandler<GetCategoriesQuery, IReadOnlyList<CategoryResponse>> handler, CancellationToken ct) => (await handler.HandleAsync(new GetCategoriesQuery(), ct)).ToOk());
        api.MapPut("/categories/{id:guid}", async (Guid id, SaveCategoryCommand command, ICommandHandler<SaveCategoryCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command with { Id = id }, ct)).ToNoContent());
        api.MapPost("/categories/{id:guid}/remove", async (Guid id, ICommandHandler<RemoveCategoryCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemoveCategoryCommand(id), ct)).ToNoContent());
    }
}

/// <summary>Products from and into a spreadsheet.</summary>
internal sealed class ImportEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/products/export", async (bool? template, IQueryHandler<ExportProductsQuery, byte[]> handler, CancellationToken ct) =>
        {
            var file = await handler.HandleAsync(new ExportProductsQuery(template == true), ct);
            return file.IsSuccess ? Results.File(file.Value, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", template == true ? "products to fill in.xlsx" : "products.xlsx") : ApiResults.Problem(file.Error);
        });
        // A file with thousands of products is larger than other requests.
        api.MapPost("/products/import/preview", async (PreviewImportQuery query, IQueryHandler<PreviewImportQuery, ImportPreview> handler, CancellationToken ct) => (await handler.HandleAsync(query, ct)).ToOk())
            .WithMetadata(new LargeRequest());
        api.MapPost("/products/import", async (ImportProductsCommand command, ICommandHandler<ImportProductsCommand, ImportResponse> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToOk())
            .WithMetadata(new LargeRequest());
    }

    private sealed class LargeRequest : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => 6_000_000;
    }
}
