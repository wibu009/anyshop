using System.Text.Json;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.Gateways.GetGateways;

internal sealed class GetGatewaysQueryHandler(
    IEnumerable<IPaymentGateway> gateways, IReadDb db, ISecretBox secrets, GatewayRules rules, Currency currency) : IQueryHandler<GetGatewaysQuery, GatewaysResponse>
{
    public async Task<Result<GatewaysResponse>> HandleAsync(GetGatewaysQuery query, CancellationToken ct)
    {
        var setups = await db.Query<GatewaySetup>().Where(s => s.IsCurrent).ToDictionaryAsync(s => s.Gateway, ct);
        return new GatewaysResponse(secrets.IsReady,
        [
            .. gateways.Select(g => g.Info).Select(info => new GatewayResponse(info.Key, info.Name, info.Description, info.Currencies.Contains(currency.Code),
                [.. info.Fields.Select(f => new GatewayFieldResponse(f.Key, f.Name, f.Description, f.MaxLength, f.IsSecret))], rules.Environments,
                new Uri(rules.WebUrl, $"/api/gateways/{info.Key}/notify"),
                setups.GetValueOrDefault(info.Key) is { } setup
                    ? new GatewaySetupResponse(setup.Environment, JsonSerializer.Deserialize<Dictionary<string, string>>(setup.Values)!, setup.CreatedAt, setup.TestedAt, setup.IsEnabled)
                    : null)),
        ]);
    }
}
