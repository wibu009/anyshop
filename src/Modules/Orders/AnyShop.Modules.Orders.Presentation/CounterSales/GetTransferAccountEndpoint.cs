using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.CounterSales.GetTransferAccount;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.CounterSales;

internal sealed class GetTransferAccountEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder api) =>
        api.MapGet("/counter-sales/transfer-account", async (
            IQueryHandler<GetTransferAccountQuery, TransferAccountResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetTransferAccountQuery(), ct)).ToOk());
}
