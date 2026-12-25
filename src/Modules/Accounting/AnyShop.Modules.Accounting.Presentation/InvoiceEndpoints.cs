using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Accounting.Application.Invoices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Accounting.Presentation;

internal sealed class InvoiceEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/invoices", async (string? status, Guid? before, IQueryHandler<GetInvoicesQuery, InvoicesResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetInvoicesQuery(status, before), ct)).ToOk());
        api.MapGet("/invoices/account", async (IQueryHandler<GetInvoiceAccountQuery, InvoiceAccountResponse> handler, CancellationToken ct) => (await handler.HandleAsync(new GetInvoiceAccountQuery(), ct)).ToOk());
        api.MapPost("/invoices/account/forms", async (FindInvoiceFormsCommand command, ICommandHandler<FindInvoiceFormsCommand, IReadOnlyList<InvoiceForm>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPost("/invoices/account", async (ConnectInvoicesCommand command, ICommandHandler<ConnectInvoicesCommand, Guid> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/invoices/account/remove", async (ICommandHandler<DisconnectInvoicesCommand, bool> handler, CancellationToken ct) => (await handler.HandleAsync(new DisconnectInvoicesCommand(), ct)).ToNoContent());
        api.MapGet("/invoices/{id:guid}/file", async (Guid id, IQueryHandler<GetInvoiceFileQuery, InvoiceFile> handler, CancellationToken ct) =>
        {
            var file = await handler.HandleAsync(new GetInvoiceFileQuery(id), ct);
            return file.IsSuccess ? Results.File(file.Value.Pdf, "application/pdf", file.Value.Name) : ApiResults.Problem(file.Error);
        });

        var order = api.MapGroup("/orders/{orderId:guid}/invoices");
        order.MapGet("/", async (Guid orderId, IQueryHandler<GetOrderInvoicesQuery, OrderInvoices> handler, CancellationToken ct) => (await handler.HandleAsync(new GetOrderInvoicesQuery(orderId), ct)).ToOk());
        order.MapPost("/", async (Guid orderId, BuyerBody body, ICommandHandler<WriteInvoiceCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new WriteInvoiceCommand(orderId, body.Buyer), ct)).ToNoContent());
        order.MapPost("/{id:guid}/replace", async (Guid orderId, Guid id, ReplaceBody body, ICommandHandler<ReplaceInvoiceCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReplaceInvoiceCommand(body.Id, orderId, id, body.Buyer), ct)).ToNoContent());
        order.MapPost("/{id:guid}/again", async (Guid orderId, Guid id, BuyerBody body, ICommandHandler<TryInvoiceAgainCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new TryInvoiceAgainCommand(orderId, id, body.Buyer), ct)).ToNoContent());
        order.MapPost("/{id:guid}/give-up", async (Guid orderId, Guid id, ICommandHandler<GiveInvoiceUpCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GiveInvoiceUpCommand(orderId, id), ct)).ToNoContent());
    }

    /// <param name="Id">Of the new invoice.</param>
    private sealed record ReplaceBody(Guid Id, BuyerInput? Buyer = null);
    private sealed record BuyerBody(BuyerInput? Buyer = null);
}
