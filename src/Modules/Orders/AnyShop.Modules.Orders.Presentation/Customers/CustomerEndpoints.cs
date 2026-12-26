using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Customers;

internal sealed class CustomerEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/customers", async (string? text, bool? owing, IQueryHandler<GetCustomersQuery, CustomersResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCustomersQuery(text, owing == true), ct)).ToOk());
        api.MapGet("/customers/find", async (string? text, IQueryHandler<FindCustomersQuery, IReadOnlyList<CustomerMatch>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new FindCustomersQuery(text), ct)).ToOk());
        api.MapGet("/customers/{id:guid}", async (Guid id, IQueryHandler<GetCustomerQuery, CustomerHistory> handler, CancellationToken ct) => (await handler.HandleAsync(new GetCustomerQuery(id), ct)).ToOk());
        api.MapGet("/customers/{id:guid}/match", async (Guid id, IQueryHandler<GetCustomerMatchQuery, CustomerMatch> handler, CancellationToken ct) => (await handler.HandleAsync(new GetCustomerMatchQuery(id), ct)).ToOk());
        api.MapPut("/customers/{id:guid}", async (Guid id, CustomerBody body, ICommandHandler<SaveCustomerCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SaveCustomerCommand(id, body.Name, body.Phone, body.Note, body.CreditLimit, body.GroupId), ct)).ToNoContent());
        api.MapGet("/customer-groups", async (IQueryHandler<GetCustomerGroupsQuery, IReadOnlyList<CustomerGroupResponse>> handler, CancellationToken ct) => (await handler.HandleAsync(new GetCustomerGroupsQuery(), ct)).ToOk());
        api.MapPut("/customer-groups/{id:guid}", async (Guid id, GroupBody body, ICommandHandler<SaveCustomerGroupCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SaveCustomerGroupCommand(id, body.Name, body.Percent), ct)).ToNoContent());
        api.MapPost("/customer-groups/{id:guid}/remove", async (Guid id, ICommandHandler<RemoveCustomerGroupCommand, Guid> handler, CancellationToken ct) => (await handler.HandleAsync(new RemoveCustomerGroupCommand(id), ct)).ToNoContent());
        api.MapPost("/customers/{id:guid}/pay", async (Guid id, PaymentBody body, ICommandHandler<PayDebtCommand, SaveOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PayDebtCommand(body.Id, id, body.LocationId, body.Amount, body.CashShiftId, body.Transfer), ct)).ToNoContent());
        api.MapPost("/customers/{id:guid}/points", async (Guid id, PointsBody body, ICommandHandler<CorrectPointsCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CorrectPointsCommand(body.Id, id, body.Points, body.Reason), ct)).ToNoContent());
        api.MapPost("/customers/{id:guid}/remove", async (Guid id, ICommandHandler<RemoveCustomerCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemoveCustomerCommand(id), ct)).ToNoContent());
    }

    /// <param name="Id">Of the correction.</param>
    private sealed record PointsBody(Guid Id, long? Points, string? Reason);

    private sealed record CustomerBody(string? Name, string? Phone, string? Note, decimal? CreditLimit, Guid? GroupId = null);

    private sealed record GroupBody(string? Name, decimal? Percent);

    /// <param name="Id">Of the payment.</param>
    private sealed record PaymentBody(Guid Id, Guid LocationId, decimal? Amount, Guid? CashShiftId, TransferPart? Transfer);
}
