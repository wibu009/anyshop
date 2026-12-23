using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Suppliers;
using AnyShop.Modules.Inventory.Application.Suppliers.GetSuppliers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Suppliers;

internal sealed class GetSuppliersEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/suppliers", async (IQueryHandler<GetSuppliersQuery, IReadOnlyList<SupplierResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSuppliersQuery(), ct)).ToOk());
}
