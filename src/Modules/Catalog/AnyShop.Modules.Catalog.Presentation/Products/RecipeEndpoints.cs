using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Recipes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Products;

internal sealed class RecipeEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/products/{id:guid}/recipes", async (Guid id, IQueryHandler<GetRecipeQuery, IReadOnlyList<RecipeResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetRecipeQuery(id), ct)).ToOk());
        api.MapPut("/recipes", async (SaveRecipeCommand command, ICommandHandler<SaveRecipeCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
    }
}
