using System.Text.Json;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.AddStep;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;
using AnyShop.Modules.Orders.Application.Online.Courier;
using AnyShop.Modules.Orders.Application.Online.Places;
using AnyShop.Modules.Orders.Application.Online.ReportDelivery;
using AnyShop.Modules.Orders.Application.Online.WhereIsIt;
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
        api.MapPost("/online-orders/{id:guid}/steps", (Guid id, AddStepCommand step, Answer<AddStepCommand> answer, CancellationToken ct) =>
            answer.AfterAsync(step with { OrderId = id }, ct));
        api.MapGet("/online-orders/{id:guid}/where", async (Guid id, IQueryHandler<WhereIsOrderQuery, DeliveryMap> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new WhereIsOrderQuery(id), ct)).ToOk());
        api.MapGet("/couriers", async (Guid locationId, IQueryHandler<GetCouriersQuery, IReadOnlyList<Colleague>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCouriersQuery(locationId), ct)).ToOk());

        api.MapGet("/map", async (IQueryHandler<GetMapQuery, MapSettings> handler, CancellationToken ct) => (await handler.HandleAsync(new GetMapQuery(), ct)).ToOk());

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
        api.MapPost("/carriers/{id:guid}/remove", async (Guid id, bool? evenWithParcels, ICommandHandler<RemoveCarrierCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RemoveCarrierCommand(id, evenWithParcels ?? false), ct)).ToNoContent());
        api.MapPost("/carriers/{id:guid}/key", async (Guid id, KeyBody body, ICommandHandler<ReplaceCarrierKeyCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReplaceCarrierKeyCommand(id, body.Token, body.Code), ct)).ToNoContent());
        api.MapPost("/carriers/{id:guid}/notify", async (Guid id, HttpRequest request, ICommandHandler<ReceiveCarrierMessageCommand, bool> handler, CancellationToken ct) =>
        {
            // The signature covers every character, so the body is read as it is.
            var buffer = new byte[MostBytes + 1];
            var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
            var body = length > MostBytes ? "" : System.Text.Encoding.UTF8.GetString(buffer, 0, length);
            return (await handler.HandleAsync(new ReceiveCarrierMessageCommand(id, request.Headers["X-AnyShop-Time"], request.Headers["X-AnyShop-Signature"], body), ct)).ToNoContent();
        }).AllowAnonymous().RequireRateLimiting(RateLimits.Gateway);

        api.MapGet("/carriers/known", async (IQueryHandler<GetKnownCarriersQuery, KnownCarriers> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetKnownCarriersQuery(), ct)).ToOk());
        api.MapPost("/carriers/pick-ups", async (FindPickUpsCommand command, ICommandHandler<FindPickUpsCommand, IReadOnlyList<PickUpPlace>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToOk());
        api.MapPost("/carriers/connect", async (ConnectCarrierCommand command, ICommandHandler<ConnectCarrierCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPut("/carriers/{id:guid}/checkout", async (Guid id, CheckoutBody body, ICommandHandler<UseCarrierForCheckoutCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new UseCarrierForCheckoutCommand(id, body.IsForCheckout), ct)).ToNoContent());
        // A known carrier has a format of its own and expects "200 OK" for everything. Whoever sends it learns nothing from the answer.
        api.MapPost("/carriers/{id:guid}/events", async (Guid id, HttpRequest request, ICommandHandler<ReceiveCarrierEventCommand, bool> handler, CancellationToken ct) =>
        {
            await handler.HandleAsync(new ReceiveCarrierEventCommand(id, await ReadFieldsAsync(request, ct)), ct);
            return Results.Ok();
        }).AllowAnonymous().DisableAntiforgery().RequireRateLimiting(RateLimits.Gateway);

        api.MapGet("/online-orders/{id:guid}/parcel", async (Guid id, IQueryHandler<GetParcelQuery, ParcelResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetParcelQuery(id), ct)).ToOk());
        api.MapPost("/carrier-bookings", (BookCarrierCommand command, Answer<BookCarrierCommand> answer, CancellationToken ct) => answer.AfterAsync(command, ct));
        api.MapPost("/carrier-bookings/{id:guid}/cancel", (Guid id, Answer<CancelBookingCommand> answer, CancellationToken ct) => answer.AfterAsync(new CancelBookingCommand(id), ct));
        api.MapPost("/carrier-bookings/{id:guid}/settle", (Guid id, Answer<SettleBookingCommand> answer, CancellationToken ct) => answer.AfterAsync(new SettleBookingCommand(id), ct));
        api.MapGet("/carrier-bookings/{id:guid}/label", async (Guid id, IQueryHandler<GetLabelQuery, CarrierLabel> handler, CancellationToken ct) =>
        {
            var label = await handler.HandleAsync(new GetLabelQuery(id), ct);
            return !label.IsSuccess ? label.ToOk() : label.Value.Page is { } page ? Results.Ok(new { page }) : Results.File(label.Value.Pdf!, "application/pdf");
        });
        api.MapGet("/web-shop/places", async (HttpResponse response, IQueryHandler<GetPlacesQuery, IReadOnlyDictionary<string, IReadOnlyList<string>>> handler, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "public, max-age=86400";
            return (await handler.HandleAsync(new GetPlacesQuery(), ct)).ToOk();
        }).AllowAnonymous().RequireRateLimiting(RateLimits.Read);

        // The secret is in the body, so it never reaches a log of addresses.
        api.MapPost("/web-shop/orders/where", async (WhereIsItQuery query, IQueryHandler<WhereIsItQuery, DeliveryMap> handler, CancellationToken ct) =>
            (await handler.HandleAsync(query, ct)).ToOk()).AllowAnonymous().RequireRateLimiting(RateLimits.Read);
        api.MapPost("/web-shop/orders/door", async (ShowDoorCommand command, ICommandHandler<ShowDoorCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(command, ct)).ToNoContent()).AllowAnonymous().RequireRateLimiting(RateLimits.Order);
    }

    /// <summary>Some carriers send JSON, and others a form. Only simple values count.</summary>
    private static async Task<IReadOnlyDictionary<string, string>> ReadFieldsAsync(HttpRequest request, CancellationToken ct)
    {
        var buffer = new byte[MostBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
        var body = length > MostBytes ? "" : System.Text.Encoding.UTF8.GetString(buffer, 0, length);
        if (!body.TrimStart().StartsWith('{'))
        {
            return Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(body).ToDictionary(f => f.Key, f => f.Value.ToString());
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body)!.Where(f => f.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                .ToDictionary(f => f.Key, f => f.Value.ToString());
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }
    }

    private sealed record KeyBody(string? Token, string? Code);

    private sealed record CheckoutBody(bool IsForCheckout);

    private sealed record PositionBody(double? Latitude, double? Longitude, double? Accuracy);

    private sealed record ReportBody(DeliveryReport? Report, string? Reason, decimal? Collected);
}
