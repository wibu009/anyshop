using AnyShop.Modules.Orders.Application.Online.PayBack;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Online.CancelOrder;
using AnyShop.Modules.Orders.Application.Online.DecideRefund;
using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Online.GetSettlements;
using AnyShop.Modules.Orders.Application.Online.HandOverOrder;
using AnyShop.Modules.Orders.Application.Online.KeepOrder;
using AnyShop.Modules.Orders.Application.Online.ReceiveFailedDelivery;
using AnyShop.Modules.Orders.Application.Online.RecordTransfer;
using AnyShop.Modules.Orders.Application.Online.RefundOnline;
using AnyShop.Modules.Orders.Application.Online.RemoveContact;
using AnyShop.Modules.Orders.Application.Online.ReportDelivery;
using AnyShop.Modules.Orders.Application.Online.RequestRefund;
using AnyShop.Modules.Orders.Application.Online.SendOrder;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Online.SettleDeliveryCash;
using AnyShop.Modules.Orders.Application.Online.TakeMoney;
using AnyShop.Modules.Orders.Application.Online.TakeOrder;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Returns;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Online;

/// <summary>The work of the staff on online orders. Every change answers with the order as it is afterwards.</summary>
internal sealed class OnlineOrderEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/online-orders", async (
            bool? open, Guid? before, IQueryHandler<GetOnlineOrdersQuery, IReadOnlyList<OnlineOrderSummary>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetOnlineOrdersQuery(open ?? false, before), ct)).ToOk());
        api.MapPost("/online-orders/quote", async (QuoteOrderQuery query, IQueryHandler<QuoteOrderQuery, CartResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk());
        api.MapPost("/online-orders", async (
            TakeOrderCommand command, ICommandHandler<TakeOrderCommand, SaveOutcome> handler, IQueryHandler<GetOrderQuery, OrderResponse> orders, CancellationToken ct) =>
            await (await handler.HandleAsync(command, ct)).ToSavedAsync(() => orders.HandleAsync(new GetOrderQuery(command.Id), ct), $"/api/orders/{command.Id}"));
        api.MapPost("/online-orders/{id:guid}/cancel", (Guid id, ReasonBody body, Answer<CancelOrderCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new CancelOrderCommand(id, body.Reason), ct));
        api.MapPost("/online-orders/{id:guid}/hand-over", (Guid id, HandOverBody body, Answer<HandOverOrderCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new HandOverOrderCommand(id, body.ExpectedAmount, body.CashShiftId, body.CashReceived, body.Transfer, body.GiftCards), ct));
        api.MapPost("/online-orders/{id:guid}/money", (Guid id, MoneyBody body, Answer<TakeMoneyCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new TakeMoneyCommand(id, body.Amount, body.ExpectedDue, body.CashShiftId, body.CashReceived, body.Transfer, body.GiftCards), ct));
        api.MapPost("/online-orders/{id:guid}/pay-back", (Guid id, PayBackBody body, Answer<PayBackCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new PayBackCommand(id, body.Amount, body.ExpectedOwed, body.CashShiftId, body.OnlyGiftCards), ct));
        api.MapPost("/online-orders/{id:guid}/remove-contact", (Guid id, Answer<RemoveContactCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new RemoveContactCommand(id), ct));
        api.MapPost("/online-orders/{id:guid}/keep", (Guid id, Answer<KeepOrderCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new KeepOrderCommand(id), ct));
        api.MapPost("/bank-transfers", (RecordTransferCommand command, Answer<RecordTransferCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(command, ct));
        api.MapPost("/shipments", (SendOrderCommand command, Answer<SendOrderCommand> answer, CancellationToken ct) => answer.AfterAsync(command, ct));
        api.MapPost("/shipments/{id:guid}/report", (Guid id, ReportBody body, Answer<ReportDeliveryCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new ReportDeliveryCommand(id, body.Report, body.Reason, body.Collected, body.CourierId), ct));
        api.MapPost("/shipments/{id:guid}/came-back", (Guid id, CameBackBody body, Answer<ReceiveFailedDeliveryCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new ReceiveFailedDeliveryCommand(body.Id, id, body.Lines), ct));
        api.MapPost("/refund-requests", (RequestRefundCommand command, Answer<RequestRefundCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(command, ct));
        api.MapPost("/refund-requests/{id:guid}/approve", (Guid id, Answer<DecideRefundCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new DecideRefundCommand(id, Approve: true), ct));
        api.MapPost("/refund-requests/{id:guid}/reject", (Guid id, Answer<DecideRefundCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new DecideRefundCommand(id, Approve: false), ct));
        api.MapPost("/gateway-refunds", (RefundOnlineCommand command, Answer<RefundOnlineCommand> answer, CancellationToken ct) => answer.AfterAsync(command, ct));
        api.MapPost("/gateway-refunds/{id:guid}/decide", (Guid id, DecideBody body, Answer<DecideOnlineRefundCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new DecideOnlineRefundCommand(id, body.IsPaidBack), ct));
        api.MapGet("/delivery-cash", async (IQueryHandler<GetDeliveryCashQuery, IReadOnlyList<OwedDeliveryCash>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetDeliveryCashQuery(), ct)).ToOk());
        api.MapGet("/delivery-cash/settlements", async (IQueryHandler<GetSettlementsQuery, IReadOnlyList<SettlementResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSettlementsQuery(), ct)).ToOk());
        api.MapPost("/delivery-cash/settle", async (
            SettleDeliveryCashCommand command, ICommandHandler<SettleDeliveryCashCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
    }

    private sealed record DecideBody(bool IsPaidBack);

    private sealed record ReasonBody(string? Reason);

    private sealed record MoneyBody(decimal? Amount, decimal? ExpectedDue, Guid? CashShiftId, decimal? CashReceived, TransferPart? Transfer = null, List<CardPart>? GiftCards = null);

    private sealed record PayBackBody(decimal? Amount, decimal? ExpectedOwed, Guid? CashShiftId = null, bool OnlyGiftCards = false);

    private sealed record HandOverBody(decimal? ExpectedAmount, Guid? CashShiftId, decimal? CashReceived, TransferPart? Transfer = null, List<CardPart>? GiftCards = null);

    private sealed record ReportBody(DeliveryReport? Report, string? Reason, decimal? Collected, Guid? CourierId);

    private sealed record CameBackBody(Guid Id, List<ReturnLineInput>? Lines);
}
