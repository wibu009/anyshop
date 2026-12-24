using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.AddStep;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Online.Courier;
using AnyShop.Modules.Orders.Application.Online.ReportDelivery;
using AnyShop.Modules.Orders.Application.Online.WhereIsIt;
using AnyShop.Modules.Orders.Domain.Online;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Online;

/// <summary>Following the goods from the shop to the door.</summary>
internal sealed class DeliveryEndpoints : IEndpoint
{
    /// <summary>A message has a few short texts.</summary>
    private const int MostBytes = 8_192;

    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/online-orders/{id:guid}/steps", (Guid id, StepBody body, Answer<AddStepCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(new AddStepCommand(body.Id, id, body.Kind, body.Place, body.Note, body.ArriveUntil), ct));
        api.MapGet("/online-orders/{id:guid}/where", async (Guid id, IQueryHandler<WhereIsOrderQuery, DeliveryMap> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new WhereIsOrderQuery(id), ct)).ToOk());
        api.MapGet("/couriers", async (Guid locationId, IQueryHandler<GetCouriersQuery, IReadOnlyList<Colleague>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCouriersQuery(locationId), ct)).ToOk());

        api.MapGet("/deliveries", async (IQueryHandler<GetMyDeliveriesQuery, IReadOnlyList<MyDelivery>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetMyDeliveriesQuery(), ct)).ToOk());
        api.MapPost("/deliveries/{id:guid}/start", async (Guid id, ICommandHandler<StartTripCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new StartTripCommand(id), ct)).ToNoContent());
        api.MapPost("/deliveries/{id:guid}/position", async (Guid id, PositionBody body, ICommandHandler<SharePositionCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new SharePositionCommand(id, body.Latitude, body.Longitude, body.Accuracy), ct)).ToNoContent());
        api.MapPost("/deliveries/{id:guid}/stop", async (Guid id, ICommandHandler<StopSharingCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new StopSharingCommand(id), ct)).ToNoContent());
        api.MapPost("/deliveries/{id:guid}/report", async (Guid id, ReportBody body, ICommandHandler<ReportDeliveryCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReportDeliveryCommand(id, body.Report, body.Reason, body.Collected), ct)).ToNoContent());

        api.MapGet("/carriers", async (IQueryHandler<GetCarriersQuery, IReadOnlyList<CarrierResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCarriersQuery(), ct)).ToOk());
        api.MapPost("/carriers", async (AddCarrierCommand command, ICommandHandler<AddCarrierCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/carriers/{id:guid}/remove", async (Guid id, ICommandHandler<RemoveCarrierCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemoveCarrierCommand(id), ct)).ToNoContent());
        api.MapPost("/carriers/{id:guid}/notify", async (Guid id, HttpRequest request, ICommandHandler<ReceiveCarrierMessageCommand, bool> handler, CancellationToken ct) =>
        {
            // The signature covers every character, so the body is read as it is.
            var buffer = new byte[MostBytes + 1];
            var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
            var body = length > MostBytes ? "" : System.Text.Encoding.UTF8.GetString(buffer, 0, length);
            return (await handler.HandleAsync(new ReceiveCarrierMessageCommand(id, request.Headers["X-AnyShop-Time"], request.Headers["X-AnyShop-Signature"], body), ct)).ToNoContent();
        }).AllowAnonymous().RequireRateLimiting(RateLimits.Gateway);

        // The secret is in the body, so it never reaches a log of addresses.
        api.MapPost("/web-shop/orders/where", async (WhereIsItQuery query, IQueryHandler<WhereIsItQuery, DeliveryMap> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk()).AllowAnonymous().RequireRateLimiting(RateLimits.Read);
        api.MapPost("/web-shop/orders/door", async (ShowDoorCommand command, ICommandHandler<ShowDoorCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent()).AllowAnonymous().RequireRateLimiting(RateLimits.Order);
    }

    private sealed record StepBody(Guid Id, DeliveryStepKind? Kind, string? Place, string? Note, DateOnly? ArriveUntil);

    private sealed record PositionBody(double? Latitude, double? Longitude, double? Accuracy);

    private sealed record ReportBody(DeliveryReport? Report, string? Reason, decimal? Collected);
}
