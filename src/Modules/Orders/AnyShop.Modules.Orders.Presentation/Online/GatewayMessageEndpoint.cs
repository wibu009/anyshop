using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Online.ReceiveGatewayMessage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;

namespace AnyShop.Modules.Orders.Presentation.Online;

/// <summary>Where payment gateways send their messages. Some use the address, others a form.</summary>
internal sealed class GatewayMessageEndpoint : IEndpoint
{
    /// <summary>Real messages have about a dozen.</summary>
    private const int MostValues = 50;

    public void Map(IEndpointRouteBuilder api)
    {
        var messages = api.MapGroup("/gateways/{key}").AllowAnonymous().RequireRateLimiting(RateLimits.Gateway);
        messages.MapGet("/notify", (string key, HttpRequest request, ICommandHandler<ReceiveGatewayMessageCommand, IReadOnlyDictionary<string, string>?> handler, CancellationToken ct) => ReceiveAsync(key, request.Query, handler, ct));
        messages.MapPost("/notify", async (string key, HttpRequest request, ICommandHandler<ReceiveGatewayMessageCommand, IReadOnlyDictionary<string, string>?> handler, CancellationToken ct) =>
            await ReceiveAsync(key, request.HasFormContentType ? await request.ReadFormAsync(ct) : request.Query, handler, ct));
    }

    private static async Task<IResult> ReceiveAsync(string key, IEnumerable<KeyValuePair<string, StringValues>> values, ICommandHandler<ReceiveGatewayMessageCommand, IReadOnlyDictionary<string, string>?> handler, CancellationToken ct)
    {
        // A value that is there twice could be read in two ways, so it is none.
        var message = values.Where(v => v.Value.Count == 1).Take(MostValues).ToDictionary(v => v.Key, v => v.Value.ToString());
        var reply = await handler.HandleAsync(new ReceiveGatewayMessageCommand(key, message), ct);
        return reply is { IsSuccess: true, Value: null } ? TypedResults.NotFound() : reply.ToOk();
    }
}
