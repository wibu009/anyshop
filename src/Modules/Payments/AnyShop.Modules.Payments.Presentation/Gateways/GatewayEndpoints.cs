using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Application.Gateways;
using AnyShop.Modules.Payments.Application.Gateways.ChangeGateway;
using AnyShop.Modules.Payments.Application.Gateways.EnableGateway;
using AnyShop.Modules.Payments.Application.Gateways.GetGateways;
using AnyShop.Modules.Payments.Application.Gateways.TestGateway;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Payments.Presentation.Gateways;

/// <summary>How the owner sets up a payment gateway.</summary>
internal sealed class GatewayEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/payment-gateways", async (IQueryHandler<GetGatewaysQuery, GatewaysResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGatewaysQuery(), ct)).ToOk());
        api.MapPut("/payment-gateways/{key}", async (
            string key, SetupBody body, ICommandHandler<ChangeGatewayCommand, SensitiveOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChangeGatewayCommand(key, body.Environment, body.Values), ct)).ToOk());
        api.MapPost("/payment-gateways/{key}/test", async (
            string key, HttpContext context, ICommandHandler<TestGatewayCommand, Uri> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new TestGatewayCommand(key, context.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1"), ct)).ToOk());
        api.MapPost("/payment-gateways/{key}/check-test", async (
            string key, ICommandHandler<CheckGatewayTestCommand, TestOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CheckGatewayTestCommand(key), ct)).ToOk());
        api.MapPost("/payment-gateways/{key}/enable", async (string key, ICommandHandler<EnableGatewayCommand, string> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new EnableGatewayCommand(key), ct)).ToNoContent());
        api.MapPost("/payment-gateways/{key}/disable", async (string key, ICommandHandler<DisableGatewayCommand, string> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new DisableGatewayCommand(key), ct)).ToNoContent());
    }

    private sealed record SetupBody(GatewayEnvironment? Environment, Dictionary<string, string?>? Values);
}
