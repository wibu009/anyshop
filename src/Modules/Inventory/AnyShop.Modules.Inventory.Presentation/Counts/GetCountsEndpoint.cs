using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Counts.GetCounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Counts;

internal sealed class GetCountsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/stock-counts", async (IQueryHandler<GetCountsQuery, IReadOnlyList<CountSummaryResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCountsQuery(), ct)).ToOk());
}
