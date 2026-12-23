using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Counts;
using AnyShop.Modules.Inventory.Application.Counts.GetCount;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Counts;

internal sealed class GetCountEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/stock-counts/{id:guid}", async (
            Guid id, IQueryHandler<GetCountQuery, CountResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCountQuery(id), ct)).ToOk());
}
