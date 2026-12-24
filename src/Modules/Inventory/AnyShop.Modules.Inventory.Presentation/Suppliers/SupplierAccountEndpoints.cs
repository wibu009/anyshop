using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Inventory.Application.Suppliers.SendBack;
using AnyShop.Modules.Inventory.Application.Suppliers.SupplierAccounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Inventory.Presentation.Suppliers;

internal sealed class SupplierAccountEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/suppliers/debts", async (IQueryHandler<GetSupplierDebtsQuery, IReadOnlyList<SupplierDebt>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSupplierDebtsQuery(), ct)).ToOk());
        api.MapGet("/suppliers/{id:guid}/account", async (Guid id, IQueryHandler<GetSupplierAccountQuery, SupplierAccountResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSupplierAccountQuery(id), ct)).ToOk());
        api.MapPost("/supplier-returns", async (SendBackCommand command, ICommandHandler<SendBackCommand, SaveOutcome> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent());
    }
}
