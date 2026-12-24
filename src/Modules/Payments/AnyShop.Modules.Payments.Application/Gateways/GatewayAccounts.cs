using System.Text.Json;
using AnyShop.Common.Application.Secrets;
using AnyShop.Modules.Payments.Domain.Gateways;

namespace AnyShop.Modules.Payments.Application.Gateways;

/// <summary>Opens and closes the secrets of a gateway. Nothing else in the application sees them.</summary>
internal sealed class GatewayAccounts(IEnumerable<IPaymentGateway> gateways, ISecretBox secrets)
{
    public IPaymentGateway? Find(string key) => gateways.SingleOrDefault(g => g.Info.Key == key);

    public string Close(string gateway, IReadOnlyDictionary<string, string> values) => secrets.Close(Purpose(gateway), JsonSerializer.Serialize(values));

    /// <returns>Null if the owner removed the secrets, or if the server has another key now.</returns>
    public GatewayAccount? Open(GatewaySetup setup)
    {
        if (setup.Secrets is null || secrets.Open(Purpose(setup.Gateway), setup.Secrets) is not { } json)
        {
            return null;
        }

        var values = JsonSerializer.Deserialize<Dictionary<string, string>>(setup.Values)!;
        foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, string>>(json)!)
        {
            values[key] = value;
        }

        return new GatewayAccount(Enum.Parse<GatewayEnvironment>(setup.Environment), values);
    }

    private static string Purpose(string gateway) => $"gateway:{gateway}";
}
