namespace AnyShop.Modules.Payments.Application.Gateways;

/// <param name="HasSimulator">Only in Development. Elsewhere, nobody can choose the practice gateway.</param>
/// <param name="WebUrl">Where customers come back to.</param>
public sealed record GatewayRules(bool HasSimulator, Uri WebUrl)
{
    public IReadOnlyList<GatewayEnvironment> Environments =>
        [.. Enum.GetValues<GatewayEnvironment>().Where(e => HasSimulator || e != GatewayEnvironment.Practice)];
}
